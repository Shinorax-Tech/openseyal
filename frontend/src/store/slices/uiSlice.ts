import { AppStateCreator, UISlice } from '../types';

export const createUISlice: AppStateCreator<UISlice> = (set) => ({
  viewModes: {},
  lastTabs: {},
  isSidebarCollapsed: false,
  expandedSidebarSections: {},
  activeModal: null,
  globalSearchQuery: '',

  toggleSidebar: () =>
    set(
      (state) => ({
        isSidebarCollapsed: !state.isSidebarCollapsed,
      }),
      false,
      'ui/toggleSidebar',
    ),

  setSidebarCollapsed: (collapsed: boolean) =>
    set(
      () => ({
        isSidebarCollapsed: collapsed,
      }),
      false,
      'ui/setSidebarCollapsed',
    ),

  toggleSidebarSection: (sectionId: string) =>
    set(
      (state) => ({
        expandedSidebarSections: {
          ...state.expandedSidebarSections,
          [sectionId]: !state.expandedSidebarSections[sectionId],
        },
      }),
      false,
      'ui/toggleSidebarSection',
    ),

  setSidebarSectionExpanded: (sectionId: string, expanded: boolean) =>
    set(
      (state) => ({
        expandedSidebarSections: {
          ...state.expandedSidebarSections,
          [sectionId]: expanded,
        },
      }),
      false,
      'ui/setSidebarSectionExpanded',
    ),

  openModal: (modalId: string) =>
    set(
      () => ({
        activeModal: modalId,
      }),
      false,
      'ui/openModal',
    ),

  closeModal: () =>
    set(
      () => ({
        activeModal: null,
      }),
      false,
      'ui/closeModal',
    ),

  setGlobalSearchQuery: (query: string) =>
    set(
      () => ({
        globalSearchQuery: query,
      }),
      false,
      'ui/setGlobalSearchQuery',
    ),

  setViewMode: (key, mode) =>
    set((state) => ({ viewModes: { ...state.viewModes, [key]: mode } }), false, 'ui/setViewMode'),

  setLastTab: (key, tab) =>
    set((state) => ({ lastTabs: { ...state.lastTabs, [key]: tab } }), false, 'ui/setLastTab'),
});
