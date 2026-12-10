import type { Activity, ActivityRequest, Opportunity, OpportunityRequest, Organization, OrganizationRequest } from '../api/crmTypes';

/** Richiesta PUT completa a partire da un'attività (la PUT sostituisce tutti i campi). */
export function activityToRequest(a: Activity, patch: Partial<ActivityRequest> = {}): ActivityRequest {
  return {
    type: a.type, title: a.title, activityAt: a.activityAt, dueAt: a.dueAt, status: a.status, outcome: a.outcome,
    notes: a.notes, ...patch,
  };
}

/** Richiesta PUT completa a partire da una trattativa (la PUT sostituisce tutti i campi). */
export function opportunityToRequest(o: Opportunity, patch: Partial<OpportunityRequest> = {}): OpportunityRequest {
  return {
    campaignId: o.campaignId, organizationId: o.organizationId, priority: o.priority, probability: o.probability,
    expectedValue: o.expectedValue, expectedCosts: o.expectedCosts, firstContactDate: o.firstContactDate,
    lastContactDate: o.lastContactDate, nextAction: o.nextAction, nextActionDate: o.nextActionDate,
    leadSource: o.leadSource, notes: o.notes, ...patch,
  };
}

/** Converte una scheda esistente in richiesta PUT (la PUT sostituisce tutti i campi). */
export function organizationToRequest(o: Organization, patch: Partial<OrganizationRequest> = {}): OrganizationRequest {
  return {
    name: o.name, categories: o.categories, address: o.address, postalCode: o.postalCode, city: o.city,
    province: o.province, region: o.region, country: o.country, website: o.website, email: o.email, phone: o.phone,
    capacity: o.capacity, spacesAndTech: o.spacesAndTech, programming: o.programming, codiceFiscale: o.codiceFiscale,
    sourceUrl: o.sourceUrl, sourceText: o.sourceText, verifiedAt: o.verifiedAt, reliability: o.reliability,
    notes: o.notes, campaignIds: o.campaignIds, ...patch,
  };
}
