use std::{
  error::Error,
  sync::{Arc, Condvar, Mutex, OnceLock},
  thread,
  time::{Duration, Instant},
};

use wayland_client::{
  Connection, Dispatch, QueueHandle,
  protocol::{wl_registry, wl_seat},
};
use wayland_protocols_plasma::idle::client::{org_kde_kwin_idle, org_kde_kwin_idle_timeout};

const IDLE_THRESHOLD: Duration = Duration::from_secs(180);
const IDLE_THRESHOLD_MILLIS: u32 = 180_000;
const START_TIMEOUT: Duration = Duration::from_secs(2);

#[derive(Default)]
struct Snapshot {
  idle_since: Option<Instant>,
  error: Option<String>,
  ready: bool,
}

type SharedSnapshot = Arc<(Mutex<Snapshot>, Condvar)>;

static SNAPSHOT: OnceLock<SharedSnapshot> = OnceLock::new();

pub(super) fn get_idle_time() -> Result<Duration, Box<dyn Error>> {
  let shared = SNAPSHOT.get_or_init(start_monitor).clone();
  let (snapshot, changed) = &*shared;
  let mut snapshot = snapshot
    .lock()
    .map_err(|_| "KDE idle state is unavailable")?;
  if !snapshot.ready {
    let (updated, _) = changed
      .wait_timeout_while(snapshot, START_TIMEOUT, |snapshot| !snapshot.ready)
      .map_err(|_| "KDE idle state is unavailable")?;
    snapshot = updated;
  }

  if !snapshot.ready {
    return Err("KDE idle monitor did not initialize".into());
  }

  if let Some(error) = &snapshot.error {
    return Err(error.clone().into());
  }

  Ok(
    snapshot
      .idle_since
      .map(|since| IDLE_THRESHOLD + since.elapsed())
      .unwrap_or(Duration::ZERO),
  )
}

fn start_monitor() -> SharedSnapshot {
  let shared = Arc::new((Mutex::new(Snapshot::default()), Condvar::new()));
  let thread_shared = shared.clone();
  let spawn_result = thread::Builder::new()
    .name("kde-wayland-idle-monitor".to_string())
    .spawn(move || run_monitor(thread_shared));

  if let Err(error) = spawn_result {
    set_start_error(
      &shared,
      format!("Could not start KDE idle monitor: {error}"),
    );
  }
  shared
}

fn run_monitor(shared: SharedSnapshot) {
  if let Err(error) = run_wayland_monitor(&shared) {
    set_start_error(&shared, error.to_string());
  }
}

fn run_wayland_monitor(shared: &SharedSnapshot) -> Result<(), Box<dyn Error>> {
  let connection = Connection::connect_to_env()?;
  let mut queue = connection.new_event_queue();
  let queue_handle = queue.handle();
  let mut state = MonitorState {
    shared: shared.clone(),
    idle_manager: None,
    seat: None,
    _idle_timeout: None,
  };

  connection.display().get_registry(&queue_handle, ());
  queue.roundtrip(&mut state)?;

  let idle_manager = state
    .idle_manager
    .as_ref()
    .ok_or("KDE Wayland idle protocol is unavailable")?;
  let seat = state.seat.as_ref().ok_or("Wayland seat is unavailable")?;
  state._idle_timeout =
    Some(idle_manager.get_idle_timeout(seat, IDLE_THRESHOLD_MILLIS, &queue_handle, ()));
  connection.flush()?;
  set_ready(shared);

  loop {
    queue.blocking_dispatch(&mut state)?;
  }
}

fn set_start_error(shared: &SharedSnapshot, error: String) {
  if let Ok(mut snapshot) = shared.0.lock() {
    snapshot.error = Some(error);
    snapshot.ready = true;
    shared.1.notify_all();
  }
}

fn set_ready(shared: &SharedSnapshot) {
  if let Ok(mut snapshot) = shared.0.lock() {
    snapshot.ready = true;
    shared.1.notify_all();
  }
}

struct MonitorState {
  shared: SharedSnapshot,
  idle_manager: Option<org_kde_kwin_idle::OrgKdeKwinIdle>,
  seat: Option<wl_seat::WlSeat>,
  _idle_timeout: Option<org_kde_kwin_idle_timeout::OrgKdeKwinIdleTimeout>,
}

impl Dispatch<wl_registry::WlRegistry, ()> for MonitorState {
  fn event(
    state: &mut Self,
    registry: &wl_registry::WlRegistry,
    event: wl_registry::Event,
    _: &(),
    _: &Connection,
    queue_handle: &QueueHandle<Self>,
  ) {
    let wl_registry::Event::Global {
      name,
      interface,
      version,
    } = event
    else {
      return;
    };

    match interface.as_str() {
      "org_kde_kwin_idle" if state.idle_manager.is_none() => {
        state.idle_manager = Some(registry.bind(name, version.min(1), queue_handle, ()))
      }
      "wl_seat" if state.seat.is_none() => {
        state.seat = Some(registry.bind(name, version.min(1), queue_handle, ()))
      }
      _ => {}
    }
  }
}

impl Dispatch<wl_seat::WlSeat, ()> for MonitorState {
  fn event(
    _: &mut Self,
    _: &wl_seat::WlSeat,
    _: wl_seat::Event,
    _: &(),
    _: &Connection,
    _: &QueueHandle<Self>,
  ) {
  }
}

impl Dispatch<org_kde_kwin_idle::OrgKdeKwinIdle, ()> for MonitorState {
  fn event(
    _: &mut Self,
    _: &org_kde_kwin_idle::OrgKdeKwinIdle,
    _: org_kde_kwin_idle::Event,
    _: &(),
    _: &Connection,
    _: &QueueHandle<Self>,
  ) {
  }
}

impl Dispatch<org_kde_kwin_idle_timeout::OrgKdeKwinIdleTimeout, ()> for MonitorState {
  fn event(
    state: &mut Self,
    _: &org_kde_kwin_idle_timeout::OrgKdeKwinIdleTimeout,
    event: org_kde_kwin_idle_timeout::Event,
    _: &(),
    _: &Connection,
    _: &QueueHandle<Self>,
  ) {
    if let Ok(mut snapshot) = state.shared.0.lock() {
      match event {
        org_kde_kwin_idle_timeout::Event::Idle => {
          snapshot.idle_since = Some(Instant::now());
        }
        org_kde_kwin_idle_timeout::Event::Resumed => snapshot.idle_since = None,
        _ => {}
      }
    }
  }
}
