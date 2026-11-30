import type { FieldErrors, Item, ItemDetail, ItemInput, MovementType, ReorderItem, Role, StaffUser, User } from './types';

export class ApiError extends Error {
  status: number;
  fields: FieldErrors;

  constructor(message: string, status: number, fields: FieldErrors = {}) {
    super(message);
    this.status = status;
    this.fields = fields;
  }
}

// Called when the server says we're not signed in (e.g. the session expired), so the app can show the login page.
let unauthorizedHandler: (() => void) | null = null;
export function onUnauthorized(handler: () => void) {
  unauthorizedHandler = handler;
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
  if (res.status === 401 && !path.startsWith('/api/auth/')) {
    unauthorizedHandler?.();
  }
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
  me: () => request<User>('/api/auth/me'),
  login: (username: string, password: string) =>
    request<User>('/api/auth/login', { method: 'POST', body: JSON.stringify({ username, password }) }),
  logout: () => request<void>('/api/auth/logout', { method: 'POST' }),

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

  // Owner only
  listUsers: () => request<StaffUser[]>('/api/users'),
  createUser: (username: string, password: string, role: Role) =>
    request<StaffUser>('/api/users', { method: 'POST', body: JSON.stringify({ username, password, role }) }),
  deactivateUser: (id: number) => request<StaffUser>(`/api/users/${id}/deactivate`, { method: 'POST' }),
  activateUser: (id: number) => request<StaffUser>(`/api/users/${id}/activate`, { method: 'POST' }),
  resetPassword: (id: number, password: string) =>
    request<StaffUser>(`/api/users/${id}/password`, { method: 'POST', body: JSON.stringify({ password }) }),
};
