import React, { lazy } from 'react';
import { useOutlet } from 'react-router-dom';

const AttendanceHubView = lazy(() =>
  import('./me/AttendanceHubView').then((module) => ({ default: module.AttendanceHubView })),
);

export const AttendanceLayout: React.FC = () => {
  const outlet = useOutlet();

  return (
    <div className="flex flex-1 animate-in flex-col gap-6 duration-200 fade-in">
      {/* Tab Content / Outlet View */}
      <div className="flex flex-1 flex-col">{outlet ?? <AttendanceHubView />}</div>
    </div>
  );
};
