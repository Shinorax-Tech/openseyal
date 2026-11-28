use std::sync::{
    Arc, Mutex,
    atomic::{AtomicBool, Ordering},
};
use std::thread;
use std::time::{Duration, SystemTime, UNIX_EPOCH};

use serde::Serialize;
use tauri::{AppHandle, Emitter, State};

const SAMPLE_INTERVAL: Duration = Duration::from_secs(5);
const SAMPLE_EVENT: &str = "productivity-activity-sample";

#[derive(Default)]
pub struct ActivityMonitorState {
    running: Mutex<Option<Arc<AtomicBool>>>,
}

#[derive(Clone, Serialize)]
#[serde(rename_all = "camelCase")]
struct ActivitySample {
    app_name: Option<String>,
    idle_millis: Option<u64>,
    sampled_at_millis: u128,
}

#[tauri::command]
pub fn start_productivity_monitor(
    app: AppHandle,
    state: State<'_, ActivityMonitorState>,
) -> Result<(), String> {
    let mut current = state
        .running
        .lock()
        .map_err(|_| "Activity monitor state is unavailable.".to_string())?;
    if current
        .as_ref()
        .is_some_and(|flag| flag.load(Ordering::Relaxed))
    {
        return Ok(());
    }

    let running = Arc::new(AtomicBool::new(true));
    let thread_running = Arc::clone(&running);
    thread::Builder::new()
        .name("productivity-activity-monitor".to_string())
        .spawn(move || {
            let mut idle_error_reported = false;
            while thread_running.load(Ordering::Relaxed) {
                let app_name = active_win_pos_rs::get_active_window()
                    .ok()
                    .map(|window| window.app_name.trim().to_string())
                    .filter(|name| !name.is_empty());
                let idle_millis = match system_idle_time::get_idle_time() {
                    Ok(duration) => {
                        if idle_error_reported {
                            #[cfg(debug_assertions)]
                            log::info!("Productivity idle-time reads recovered");
                            idle_error_reported = false;
                        }
                        Some(duration.as_millis().min(u64::MAX as u128) as u64)
                    }
                    Err(error) => {
                        if !idle_error_reported {
                            #[cfg(debug_assertions)]
                            log::warn!("Could not read productivity idle time: {error}");
                            idle_error_reported = true;
                        }
                        None
                    }
                };
                let sampled_at_millis = SystemTime::now()
                    .duration_since(UNIX_EPOCH)
                    .unwrap_or_default()
                    .as_millis();

                #[cfg(debug_assertions)]
                log::info!(
                    "Productivity sample: app={:?}, idle_ms={:?}, sampled_at_ms={}",
                    app_name,
                    idle_millis,
                    sampled_at_millis
                );

                if app
                    .emit(
                        SAMPLE_EVENT,
                        ActivitySample {
                            app_name,
                            idle_millis,
                            sampled_at_millis,
                        },
                    )
                    .is_err()
                {
                    break;
                }
                thread::sleep(SAMPLE_INTERVAL);
            }
        })
        .map_err(|error| format!("Could not start activity monitoring: {error}"))?;

    *current = Some(running);
    Ok(())
}

#[tauri::command]
pub fn stop_productivity_monitor(state: State<'_, ActivityMonitorState>) -> Result<(), String> {
    let mut current = state
        .running
        .lock()
        .map_err(|_| "Activity monitor state is unavailable.".to_string())?;
    if let Some(running) = current.take() {
        running.store(false, Ordering::Relaxed);
    }
    Ok(())
}
