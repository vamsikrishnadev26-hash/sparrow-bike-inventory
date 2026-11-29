import type { ItemFilters } from '../api';
import { formatPrice } from '../format';
import type { Item, MovementType } from '../types';

export const CATEGORIES = ['Parts', 'Accessories', 'Tools', 'Bikes'] as const;

interface Props {
  items: Item[];
  loading: boolean;
  filters: ItemFilters;
  onFiltersChange: (filters: ItemFilters) => void;
  onOpen: (itemId: number, action?: MovementType) => void;
}

export default function InventoryTable({ items, loading, filters, onFiltersChange, onOpen }: Props) {
  const isFiltered = Boolean(filters.search || filters.category || filters.lowStock);

  return (
    <section>
      <div className="toolbar">
        <input
          type="search"
          placeholder="Search by name or SKU"
          aria-label="Search"
          value={filters.search}
          onChange={(e) => onFiltersChange({ ...filters, search: e.target.value })}
        />
        <select
          aria-label="Category"
          value={filters.category}
          onChange={(e) => onFiltersChange({ ...filters, category: e.target.value })}
        >
          <option value="">All categories</option>
          {CATEGORIES.map((c) => <option key={c}>{c}</option>)}
        </select>
        <label className="checkbox">
          <input
            type="checkbox"
            checked={filters.lowStock}
            onChange={(e) => onFiltersChange({ ...filters, lowStock: e.target.checked })}
          />
          Low stock only
        </label>
      </div>

      {loading ? (
        <p className="empty">Loading…</p>
      ) : items.length === 0 ? (
        <p className="empty">{isFiltered ? 'No items match these filters.' : 'No items yet. Add your first one.'}</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Item</th>
                <th>Category</th>
                <th>Bin</th>
                <th className="num">Price</th>
                <th className="num">In stock</th>
                <th aria-label="Actions" />
              </tr>
            </thead>
            <tbody>
              {items.map((item) => (
                <tr key={item.id} className="clickable" onClick={() => onOpen(item.id)}>
                  <td>
                    <div className="item-name">{item.name}</div>
                    <div className="sku">{item.sku}</div>
                  </td>
                  <td>{item.category}</td>
                  <td>{item.location || '—'}</td>
                  <td className="num">{formatPrice(item.priceCents)}</td>
                  <td className="num">
                    <span className={`qty ${item.quantity === 0 ? 'out' : item.lowStock ? 'low' : ''}`}>
                      {item.quantity}
                    </span>
                    {item.lowStock && <div className="hint">reorder at {item.reorderLevel}</div>}
                  </td>
                  <td className="actions" onClick={(e) => e.stopPropagation()}>
                    <button className="btn small" onClick={() => onOpen(item.id, 'RECEIVE')}>Receive</button>
                    <button className="btn small" disabled={item.quantity === 0} onClick={() => onOpen(item.id, 'SELL')}>Sell</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
