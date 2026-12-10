import { request } from './castingApi';

export type TagScope = 'Casting' | 'Bandi';
export type TagMode = 'Include' | 'Require' | 'Exclude';

export interface SearchTag {
  id: number;
  scope: TagScope;
  mode: TagMode;
  term: string;
  createdAt: string;
}

export const tagsApi = {
  list(scope: TagScope): Promise<SearchTag[]> {
    return request<SearchTag[]>(`/tags?scope=${scope}`);
  },

  create(scope: TagScope, mode: TagMode, term: string): Promise<SearchTag> {
    return request<SearchTag>('/tags', { method: 'POST', body: JSON.stringify({ scope, mode, term }) });
  },

  remove(id: number): Promise<void> {
    return request<void>(`/tags/${id}`, { method: 'DELETE' });
  },
};
