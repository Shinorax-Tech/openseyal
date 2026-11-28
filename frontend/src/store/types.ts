import { StateCreator } from 'zustand';
export interface UISlice {
  isSidebarCollapsed: boolean;
  expandedSidebarSections: Record<string, boolean>;
  activeModal: string | null;
  globalSearchQuery: string;
  viewModes: Record<string, ViewMode>;
  lastTabs: Record<string, string>;
  toggleSidebar: () => void;
  setSidebarCollapsed: (collapsed: boolean) => void;
  toggleSidebarSection: (sectionId: string) => void;
  setSidebarSectionExpanded: (sectionId: string, expanded: boolean) => void;
  openModal: (modalId: string) => void;
  closeModal: () => void;
  setGlobalSearchQuery: (query: string) => void;
  setViewMode: (key: string, mode: ViewMode) => void;
  setLastTab: (key: string, tab: string) => void;
}

export type ViewMode = 'list' | 'cards' | 'chart';

export type RootStore = UISlice;

export type AppStateCreator<T> = StateCreator<
  RootStore,
  [['zustand/devtools', never], ['zustand/persist', unknown]],
  [],
  T
>;
