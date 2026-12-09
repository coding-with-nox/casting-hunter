import { useCallback, useMemo, useState, type ReactNode } from 'react';
import { useSearchParams } from 'react-router';
import type { CrmBoot } from '../hooks/useCrmBoot';
import { campaignIdsForProject } from '../lib/crm-project';
import { CrmContext, opportunityOpener, type CrmContextValue } from './crm-context';
import { useProject } from './project-context';

export function CrmProvider({ boot, children }: { boot: CrmBoot; children: ReactNode }) {
  const { projectId, project } = useProject();
  const [, setSearchParams] = useSearchParams();
  const [version, setVersion] = useState(0);
  const invalidate = useCallback(() => setVersion(v => v + 1), []);

  const openOpportunity = useCallback((id: string, tab?: 'riepilogo' | 'attivita' | 'storico') => {
    opportunityOpener.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    setSearchParams(prev => {
      const next = new URLSearchParams(prev);
      next.set('opp', id);
      if (tab) next.set('tab', tab); else next.delete('tab');
      return next;
    });
  }, [setSearchParams]);

  const value = useMemo<CrmContextValue>(() => {
    const ids = projectId === 'tutti' ? null : campaignIdsForProject(project.name, boot.campaigns);
    return {
      meta: boot.meta,
      campaigns: boot.campaigns,
      projectCampaignIds: ids,
      defaultCampaignId: ids && ids.length > 0 ? ids[0] : null,
      version,
      invalidate,
      openOpportunity,
      labelOf: (list, key) => list.find(l => l.key === key)?.label ?? key ?? '',
      campaignName: id => boot.campaigns.find(c => c.id === id)?.name ?? '',
    };
  }, [boot, projectId, project.name, version, invalidate, openOpportunity]);

  return <CrmContext.Provider value={value}>{children}</CrmContext.Provider>;
}
