import React from 'react';
import { Outlet } from 'react-router-dom';

export const LeavesLayout: React.FC = () => {
  return (
    <section className="flex flex-1 flex-col gap-6">
      <Outlet />
    </section>
  );
};
