import React, { useState, useEffect, useMemo, useRef } from 'react';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Slider } from '@/components/ui/slider';
import {
  MapPin,
  Play,
  Pause,
  RotateCcw,
  Navigation,
  Clock,
  Gauge,
  AlertTriangle,
  Loader2,
} from '@/components/ui/icons';
import { useSeyalFeaturesAttendanceSessionsGetSessionRouteEndpoint } from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { format, parseISO } from 'date-fns';

interface RoutePlaybackModalProps {
  sessionId: string | null;
  employeeName?: string;
  isOpen: boolean;
  onClose: () => void;
  isStaleClosed?: boolean;
}

export const RoutePlaybackModal: React.FC<RoutePlaybackModalProps> = ({
  sessionId,
  employeeName = 'Employee',
  isOpen,
  onClose,
  isStaleClosed = false,
}) => {
  const {
    data: routeData,
    isLoading,
    error,
  } = useSeyalFeaturesAttendanceSessionsGetSessionRouteEndpoint(sessionId || '', {
    query: {
      enabled: Boolean(sessionId && isOpen),
    },
  });

  const [scrubIndex, setScrubIndex] = useState<number>(0);
  const [isPlaying, setIsPlaying] = useState<boolean>(false);
  const playTimerRef = useRef<number | null>(null);

  // Extract points
  const pings = useMemo(() => {
    return routeData?.route || [];
  }, [routeData]);

  // Reset scrub index when session changes
  useEffect(() => {
    setScrubIndex(0);
    setIsPlaying(false);
  }, [sessionId, isOpen]);

  // Playback timer loop
  useEffect(() => {
    if (isPlaying && pings.length > 1) {
      playTimerRef.current = window.setInterval(() => {
        setScrubIndex((prev) => {
          if (prev >= pings.length - 1) {
            setIsPlaying(false);
            return prev;
          }
          return prev + 1;
        });
      }, 700);
    } else {
      if (playTimerRef.current) {
        clearInterval(playTimerRef.current);
      }
    }
    return () => {
      if (playTimerRef.current) {
        clearInterval(playTimerRef.current);
      }
    };
  }, [isPlaying, pings.length]);

  // Coordinates calculation for SVG Canvas
  // Coordinates are [longitude, latitude]
  const mapProjection = useMemo(() => {
    const rawCoords: [number, number][] = [];

    if (routeData?.checkInLocation && routeData.checkInLocation.length >= 2) {
      rawCoords.push([routeData.checkInLocation[0], routeData.checkInLocation[1]]);
    }

    pings.forEach((p) => {
      if (p.coordinates && p.coordinates.length >= 2) {
        rawCoords.push([p.coordinates[0], p.coordinates[1]]);
      }
    });

    if (routeData?.checkOutLocation && routeData.checkOutLocation.length >= 2) {
      rawCoords.push([routeData.checkOutLocation[0], routeData.checkOutLocation[1]]);
    }

    if (rawCoords.length === 0) {
      return null;
    }

    let minLng = rawCoords[0][0];
    let maxLng = rawCoords[0][0];
    let minLat = rawCoords[0][1];
    let maxLat = rawCoords[0][1];

    rawCoords.forEach(([lng, lat]) => {
      if (lng < minLng) minLng = lng;
      if (lng > maxLng) maxLng = lng;
      if (lat < minLat) minLat = lat;
      if (lat > maxLat) maxLat = lat;
    });

    const lngSpan = Math.max(maxLng - minLng, 0.005);
    const latSpan = Math.max(maxLat - minLat, 0.005);

    // Padding
    const paddedMinLng = minLng - lngSpan * 0.15;
    const paddedMaxLng = maxLng + lngSpan * 0.15;
    const paddedMinLat = minLat - latSpan * 0.15;
    const paddedMaxLat = maxLat + latSpan * 0.15;

    const width = 800;
    const height = 480;

    const project = ([lng, lat]: [number, number]) => {
      const x = ((lng - paddedMinLng) / (paddedMaxLng - paddedMinLng)) * width;
      // Invert Y because SVG origin is top-left
      const y = height - ((lat - paddedMinLat) / (paddedMaxLat - paddedMinLat)) * height;
      return { x, y };
    };

    const projectedPings = pings.map((p) => {
      const coords =
        p.coordinates && p.coordinates.length >= 2
          ? ([p.coordinates[0], p.coordinates[1]] as [number, number])
          : ([minLng, minLat] as [number, number]);
      return {
        ...project(coords),
        original: p,
      };
    });

    const checkInPt =
      routeData?.checkInLocation && routeData.checkInLocation.length >= 2
        ? project([routeData.checkInLocation[0], routeData.checkInLocation[1]])
        : projectedPings[0] || { x: width / 2, y: height / 2 };

    const checkOutPt =
      routeData?.checkOutLocation && routeData.checkOutLocation.length >= 2
        ? project([routeData.checkOutLocation[0], routeData.checkOutLocation[1]])
        : projectedPings[projectedPings.length - 1] || null;

    // SVG path string
    const polylinePoints = projectedPings.map((pt) => `${pt.x},${pt.y}`).join(' ');

    return {
      width,
      height,
      checkInPt,
      checkOutPt,
      projectedPings,
      polylinePoints,
      minLng,
      maxLng,
      minLat,
      maxLat,
    };
  }, [routeData, pings]);

  const currentPing = pings[scrubIndex];
  const currentProjected = mapProjection?.projectedPings[scrubIndex];

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent layout="wide">
        <DialogHeader className="border-b border-border bg-card/90 p-5 backdrop-blur">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-3">
              <div className="flex h-10 w-10 items-center justify-center rounded-xl border border-info/30 bg-info-soft text-info">
                <Navigation className="h-5 w-5" />
              </div>
              <div>
                <DialogTitle className="flex items-center gap-2 font-serif text-lg font-semibold text-foreground">
                  GPS Route History
                  <Badge
                    variant="outline"
                    className="border-info/30 bg-info-soft text-xs font-normal text-info"
                  >
                    Location Tracking
                  </Badge>
                </DialogTitle>
                <DialogDescription className="text-xs text-muted-foreground">
                  Viewing recorded route for{' '}
                  <span className="font-medium text-foreground">{employeeName}</span>
                </DialogDescription>
              </div>
            </div>

            {isStaleClosed && (
              <Badge className="flex items-center gap-1.5 border border-destructive/30 bg-destructive-soft py-1 text-xs text-destructive">
                <AlertTriangle className="h-3.5 w-3.5" />
                Session Auto Closed
              </Badge>
            )}
          </div>
        </DialogHeader>

        <DialogBody>
          {/* Main Map Canvas Area */}
          <div className="relative flex h-[460px] w-full items-center justify-center overflow-hidden bg-secondary/80 select-none">
            {isLoading ? (
              <div className="flex flex-col items-center gap-3 text-muted-foreground">
                <Loader2 className="h-8 w-8 animate-spin text-primary" />
                <p className="text-sm">Loading route data...</p>
              </div>
            ) : error || !mapProjection || pings.length === 0 ? (
              <div className="flex max-w-sm flex-col items-center gap-3 p-6 text-center text-muted-foreground">
                <div className="flex h-12 w-12 items-center justify-center rounded-2xl border border-border bg-card text-muted-foreground">
                  <MapPin className="h-6 w-6" />
                </div>
                <p className="text-sm font-medium text-foreground">No GPS Route Recorded</p>
                <p className="text-xs text-muted-foreground">
                  Location tracking was not enabled for this session or was unavailable.
                </p>
              </div>
            ) : (
              <>
                {/* Grid Background Lines using CSS variables */}
                <div
                  className="pointer-events-none absolute inset-0 opacity-20"
                  style={{
                    backgroundImage: `
                    radial-gradient(circle at 1px 1px, var(--border) 1px, transparent 0),
                    linear-gradient(to right, var(--border) 1px, transparent 1px),
                    linear-gradient(to bottom, var(--border) 1px, transparent 1px)
                  `,
                    backgroundSize: '40px 40px, 80px 80px, 80px 80px',
                  }}
                />

                {/* Vector SVG Map Container */}
                <svg
                  viewBox={`0 0 ${mapProjection.width} ${mapProjection.height}`}
                  className="h-full w-full object-contain"
                >
                  <defs>
                    <linearGradient id="routeGradient" x1="0%" y1="0%" x2="100%" y2="100%">
                      <stop offset="0%" stopColor="var(--success)" />
                      <stop offset="50%" stopColor="var(--info)" />
                      <stop offset="100%" stopColor="var(--primary)" />
                    </linearGradient>
                    <filter id="glow" x="-20%" y="-20%" width="140%" height="140%">
                      <feGaussianBlur stdDeviation="3" result="glow" />
                      <feComposite in="SourceGraphic" in2="glow" operator="over" />
                    </filter>
                  </defs>

                  {/* Traveled Polyline */}
                  {mapProjection.polylinePoints && (
                    <>
                      <polyline
                        fill="none"
                        stroke="var(--primary-soft)"
                        strokeWidth="10"
                        strokeLinecap="round"
                        strokeLinejoin="round"
                        points={mapProjection.polylinePoints}
                      />
                      <polyline
                        fill="none"
                        stroke="url(#routeGradient)"
                        strokeWidth="3.5"
                        strokeLinecap="round"
                        strokeLinejoin="round"
                        strokeDasharray="6 3"
                        points={mapProjection.polylinePoints}
                      />
                    </>
                  )}

                  {/* Stale closure line if applicable */}
                  {isStaleClosed && mapProjection.checkOutPt && currentProjected && (
                    <line
                      x1={currentProjected.x}
                      y1={currentProjected.y}
                      x2={mapProjection.checkOutPt.x}
                      y2={mapProjection.checkOutPt.y}
                      stroke="var(--destructive)"
                      strokeWidth="2"
                      strokeDasharray="4 4"
                    />
                  )}

                  {/* Ping Waypoints */}
                  {mapProjection.projectedPings.map((pt, idx) => (
                    <circle
                      key={idx}
                      cx={pt.x}
                      cy={pt.y}
                      r={idx === scrubIndex ? 7 : 3}
                      style={{
                        fill:
                          idx === scrubIndex
                            ? 'var(--primary)'
                            : idx < scrubIndex
                              ? 'var(--success)'
                              : 'var(--muted-foreground)',
                        stroke: idx === scrubIndex ? 'var(--card)' : 'none',
                        strokeWidth: idx === scrubIndex ? 2 : 0,
                      }}
                    />
                  ))}

                  {/* Check In Pin */}
                  {mapProjection.checkInPt && (
                    <g
                      transform={`translate(${mapProjection.checkInPt.x}, ${mapProjection.checkInPt.y})`}
                    >
                      <circle
                        r="14"
                        fill="var(--success-soft)"
                        opacity="0.6"
                        className="animate-ping"
                      />
                      <circle r="7" fill="var(--success)" stroke="var(--card)" strokeWidth="2" />
                      <text
                        y="-12"
                        textAnchor="middle"
                        className="text-[10px] font-bold"
                        fill="var(--success)"
                      >
                        Check-In
                      </text>
                    </g>
                  )}

                  {/* Check Out Pin */}
                  {mapProjection.checkOutPt && (
                    <g
                      transform={`translate(${mapProjection.checkOutPt.x}, ${mapProjection.checkOutPt.y})`}
                    >
                      <circle r="14" fill="var(--destructive-soft)" opacity="0.6" />
                      <circle
                        r="7"
                        fill="var(--destructive)"
                        stroke="var(--card)"
                        strokeWidth="2"
                      />
                      <text
                        y="-12"
                        textAnchor="middle"
                        className="text-[10px] font-bold"
                        fill="var(--destructive)"
                      >
                        Check-Out
                      </text>
                    </g>
                  )}

                  {/* Active Scrubber Avatar Marker */}
                  {currentProjected && (
                    <g
                      transform={`translate(${currentProjected.x}, ${currentProjected.y})`}
                      filter="url(#glow)"
                    >
                      <circle
                        r="18"
                        fill="var(--primary-soft)"
                        opacity="0.8"
                        className="animate-pulse"
                      />
                      <circle r="9" fill="var(--primary)" stroke="var(--card)" strokeWidth="2.5" />
                      <polygon
                        points="-4,-3 4,-3 0,5"
                        fill="var(--primary-foreground)"
                        transform="translate(0, -1)"
                      />
                    </g>
                  )}
                </svg>

                {/* Floating Real-time Telemetry HUD Panel */}
                <div className="absolute top-4 right-4 flex min-w-[210px] flex-col gap-2 rounded-xl border border-border bg-card/95 p-3.5 shadow-md backdrop-blur-md">
                  <div className="flex items-center justify-between text-xs text-muted-foreground">
                    <span className="flex items-center gap-1.5 font-medium text-foreground">
                      <Clock className="h-3.5 w-3.5 text-primary" />
                      Recorded Time
                    </span>
                    <span className="font-mono font-semibold text-foreground">
                      {currentPing?.recordedAt
                        ? format(parseISO(currentPing.recordedAt), 'hh:mm:ss a')
                        : '--:--:--'}
                    </span>
                  </div>

                  <div className="flex items-center justify-between text-xs text-muted-foreground">
                    <span className="flex items-center gap-1.5 font-medium text-foreground">
                      <Gauge className="h-3.5 w-3.5 text-success" />
                      GPS Accuracy
                    </span>
                    <span className="font-mono font-semibold text-foreground">
                      {currentPing?.accuracyMeters
                        ? `±${Math.round(currentPing.accuracyMeters)}m`
                        : '±10m'}
                    </span>
                  </div>

                  <div className="flex items-center justify-between text-xs text-muted-foreground">
                    <span className="flex items-center gap-1.5 font-medium text-foreground">
                      <MapPin className="h-3.5 w-3.5 text-warning" />
                      Coordinate
                    </span>
                    <span className="font-mono text-[11px] text-muted-foreground">
                      {currentPing?.coordinates && currentPing.coordinates.length >= 2
                        ? `${currentPing.coordinates[1].toFixed(4)}, ${currentPing.coordinates[0].toFixed(4)}`
                        : 'N/A'}
                    </span>
                  </div>

                  <div className="flex justify-between border-t border-border pt-1.5 text-[11px] text-muted-foreground">
                    <span>Location Point</span>
                    <span className="font-semibold text-foreground">
                      {pings.length > 0 ? `${scrubIndex + 1} of ${pings.length}` : '0'}
                    </span>
                  </div>
                </div>

                {/* Stale closure callout if applicable */}
                {isStaleClosed && (
                  <div className="absolute bottom-4 left-4 flex items-center gap-2 rounded-xl border border-destructive/30 bg-destructive-soft px-3 py-2 text-xs text-destructive">
                    <AlertTriangle className="h-4 w-4 shrink-0" />
                    <span>Auto clocked-out due to prolonged inactivity.</span>
                  </div>
                )}
              </>
            )}
          </div>

          {/* Timeline Scrubber & Playback Controls */}
          <div className="flex flex-col gap-3 border-t border-border bg-card p-4">
            <div className="flex items-center gap-4">
              <Button
                variant="outline"
                size="icon"
                disabled={pings.length <= 1}
                onClick={() => setIsPlaying(!isPlaying)}
                className="h-10 w-10 shrink-0 cursor-pointer rounded-xl border-border bg-secondary text-foreground hover:bg-secondary/80"
              >
                {isPlaying ? (
                  <Pause className="h-4 w-4 text-warning" />
                ) : (
                  <Play className="h-4 w-4 text-success" />
                )}
              </Button>

              <Button
                variant="ghost"
                size="icon"
                disabled={pings.length <= 1}
                onClick={() => {
                  setScrubIndex(0);
                  setIsPlaying(false);
                }}
                className="h-9 w-9 shrink-0 cursor-pointer rounded-xl text-muted-foreground hover:text-foreground"
                title="Reset to Check-In"
              >
                <RotateCcw className="h-4 w-4" />
              </Button>

              <div className="flex flex-1 flex-col gap-1.5">
                <div className="flex justify-between font-mono text-xs text-muted-foreground">
                  <span>
                    Start:{' '}
                    {routeData?.checkIn
                      ? format(parseISO(routeData.checkIn), 'hh:mm a')
                      : '09:00 AM'}
                  </span>
                  <span>
                    End:{' '}
                    {routeData?.checkOut
                      ? format(parseISO(routeData.checkOut), 'hh:mm a')
                      : 'Active'}
                  </span>
                </div>
                <Slider
                  value={[scrubIndex]}
                  min={0}
                  max={Math.max(pings.length - 1, 1)}
                  step={1}
                  disabled={pings.length <= 1}
                  onValueChange={(val) => {
                    const nextVal = Array.isArray(val) ? val[0] : (val as number);
                    setScrubIndex(nextVal);
                    setIsPlaying(false);
                  }}
                  className="cursor-pointer"
                />
              </div>
            </div>
          </div>
        </DialogBody>
      </DialogContent>
    </Dialog>
  );
};
