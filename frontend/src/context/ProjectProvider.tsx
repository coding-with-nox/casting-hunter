import { useCallback, useMemo, useState, type ReactNode } from 'react';
import { PROJECTS, ProjectContext } from './project-context';

const STORAGE_KEY = 'cr.project';

function readProject(): string {
  try {
    const v = localStorage.getItem(STORAGE_KEY);
    if (v && PROJECTS.some(p => p.id === v)) return v;
  } catch { /* ignora */ }
  return 'tutti';
}

export function ProjectProvider({ children }: { children: ReactNode }) {
  const [projectId, setId] = useState<string>(readProject);

  const setProjectId = useCallback((id: string) => {
    if (!PROJECTS.some(p => p.id === id)) return;
    setId(id);
    try { localStorage.setItem(STORAGE_KEY, id); } catch { /* ignora */ }
  }, []);

  const value = useMemo(() => ({
    projectId,
    project: PROJECTS.find(p => p.id === projectId) ?? PROJECTS[PROJECTS.length - 1],
    setProjectId,
  }), [projectId, setProjectId]);

  return <ProjectContext.Provider value={value}>{children}</ProjectContext.Provider>;
}
