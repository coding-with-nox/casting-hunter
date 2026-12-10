import type { Campaign } from '../api/crmTypes';

/** Il progetto (Le mani / Penelope) corrisponde alla produzione omonima: id campagna dedotti da GET /campaigns. */
export function campaignIdsForProject(projectName: string, campaigns: Campaign[]): string[] {
  const n = projectName.trim().toLowerCase();
  return campaigns
    .filter(c => (c.productionTitle ?? '').trim().toLowerCase() === n || c.name.trim().toLowerCase().startsWith(n))
    .map(c => c.id);
}
