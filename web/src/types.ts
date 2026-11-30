export type Category = 'Parts' | 'Accessories' | 'Tools' | 'Bikes';
export type MovementType = 'RECEIVE' | 'SELL' | 'ADJUST';

export interface Item {
  id: number;
  sku: string;
  name: string;
  category: Category;
  location: string;
  priceCents: number;
  quantity: number;
  reorderLevel: number;
  lowStock: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface Movement {
  id: number;
  type: MovementType;
  quantityChange: number;
  quantityAfter: number;
  note: string;
  createdBy: string;
  createdAt: string;
}

export interface ItemDetail extends Item {
  movements: Movement[];
}

export interface ReorderItem extends Item {
  suggestedOrder: number;
}

/** Fields staff can edit. Quantity is only set when an item is first created. */
export interface ItemInput {
  sku: string;
  name: string;
  category: Category;
  location: string;
  priceCents: number;
  reorderLevel: number;
  quantity?: number;
}

export type FieldErrors = Partial<Record<string, string>>;

export type Role = 'Owner' | 'Staff';

/** The signed-in user. */
export interface User {
  username: string;
  role: Role;
}

/** A row on the owner's Staff page. */
export interface StaffUser {
  id: number;
  username: string;
  role: Role;
  isActive: boolean;
}
