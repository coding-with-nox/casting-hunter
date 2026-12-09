import { createContext, useContext } from 'react';

export interface Project { id: string; name: string }

export const PROJECTS: Project[] = [
  { id: 'le-mani', name: 'Le mani' },
  { id: 'penelope', name: 'Penelope' },
  { id: 'tutti', name: 'Tutti' },
];

export interface ProjectContextValue {
  projectId: string;
  project: Project;
  setProjectId: (id: string) => void;
}

export const ProjectContext = createContext<ProjectContextValue | null>(null);

export function useProject(): ProjectContextValue {
  const ctx = useContext(ProjectContext);
  if (!ctx) throw new Error('useProject fuori da ProjectProvider');
  return ctx;
}
