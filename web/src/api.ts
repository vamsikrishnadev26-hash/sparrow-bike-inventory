import type { FieldErrors, Item, ItemDetail, ItemInput, MovementType, ReorderItem } from './types';

export class ApiError extends Error {
  status: number;
  fields: FieldErrors;

  constructor(message: string, status: number, fields: FieldErrors = {}) {
    super(message);
    this.status = status;
    this.fields = fields;
  }
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  let res: Response;
  try {
    res = await fetch(path, {
      ...options,
      headers: { 'Content-Type': 'application/json', ...options.headers },
    });
  } catch {
    throw new ApiError('Cannot reach the server. Is it running?', 0);
  }

  const data = await res.json().catch(() => null);
  if (!res.ok) {
    throw new ApiError(data?.error?.message ?? `Request failed (${res.status})`, res.status, data?.error?.fields);
  }
  return data as T;
}

export interface ItemFilters {
  search: string;
  category: string;
  lowStock: boolean;
}

export const api = {
  listItems(filters: ItemFilters) {
    const params = new URLSearchParams();
    if (filters.search) params.set('search', filters.search);
    if (filters.category) params.set('category', filters.category);
    if (filters.lowStock) params.set('lowStock', 'true');
    return request<Item[]>(`/api/items?${params}`);
  },
  getItem: (id: number) => request<ItemDetail>(`/api/items/${id}`),
  createItem: (input: ItemInput) =>
    request<Item>('/api/items', { method: 'POST', body: JSON.stringify(input) }),
  updateItem: (id: number, input: ItemInput) =>
    request<Item>(`/api/items/${id}`, { method: 'PUT', body: JSON.stringify(input) }),
  recordMovement: (id: number, movement: { type: MovementType; quantity: number; note: string }) =>
    request<ItemDetail>(`/api/items/${id}/movements`, { method: 'POST', body: JSON.stringify(movement) }),
  reorderList: () => request<ReorderItem[]>('/api/reorder'),
};
