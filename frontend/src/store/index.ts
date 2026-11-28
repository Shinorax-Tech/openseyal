import { create } from 'zustand';
import { devtools, persist } from 'zustand/middleware';
import { RootStore } from './types';
import { createUISlice } from './slices/uiSlice';

export const useAppStore = create<RootStore>()(
  devtools(
    persist(createUISlice, {
      name: 'seyal-client-storage',
      // Only persist UI preferences
      partialize: (state) => ({
        isSidebarCollapsed: state.isSidebarCollapsed,
        expandedSidebarSections: state.expandedSidebarSections,
        viewModes: state.viewModes,
        lastTabs: state.lastTabs,
      }),
    }),
    { name: 'SeyalStore' },
  ),
);

export * from './types';
