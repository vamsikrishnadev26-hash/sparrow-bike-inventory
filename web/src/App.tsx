import { useCallback, useEffect, useState } from 'react';
import { api, type ItemFilters } from './api';
import InventoryTable from './components/InventoryTable';
import ItemDrawer from './components/ItemDrawer';
import ItemForm from './components/ItemForm';
import ReorderList from './components/ReorderList';
import type { Item, MovementType, ReorderItem } from './types';

type Tab = 'inventory' | 'reorder';

/** Which panel is open: the detail drawer (optionally with a stock action preselected) or the item form. */
type Panel =
  | { kind: 'none' }
  | { kind: 'detail'; itemId: number; action?: MovementType }
  | { kind: 'form'; item?: Item };

export default function App() {
  const [tab, setTab] = useState<Tab>('inventory');
  const [filters, setFilters] = useState<ItemFilters>({ search: '', category: '', lowStock: false });
  const [items, setItems] = useState<Item[]>([]);
  const [reorder, setReorder] = useState<ReorderItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [panel, setPanel] = useState<Panel>({ kind: 'none' });

  const refresh = useCallback(async () => {
    try {
      const [list, toReorder] = await Promise.all([api.listItems(filters), api.reorderList()]);
      setItems(list);
      setReorder(toReorder);
      setError('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not load inventory');
    } finally {
      setLoading(false);
    }
  }, [filters]);

  // Debounce so typing in the search box doesn't fire a request per keystroke.
  useEffect(() => {
    const timer = setTimeout(refresh, 200);
    return () => clearTimeout(timer);
  }, [refresh]);

  const close = () => setPanel({ kind: 'none' });

  return (
    <div className="app">
      <header className="header">
        <div>
          <h1>Sparrow Cycles</h1>
          <p className="subtitle">Parts &amp; accessories inventory</p>
        </div>
        <button className="btn primary" onClick={() => setPanel({ kind: 'form' })}>
          + New item
        </button>
      </header>

      <nav className="tabs" role="tablist">
        <button role="tab" aria-selected={tab === 'inventory'} className={tab === 'inventory' ? 'active' : ''} onClick={() => setTab('inventory')}>
          Inventory
        </button>
        <button role="tab" aria-selected={tab === 'reorder'} className={tab === 'reorder' ? 'active' : ''} onClick={() => setTab('reorder')}>
          Reorder list {reorder.length > 0 && <span className="count">{reorder.length}</span>}
        </button>
      </nav>

      {error && (
        <div className="alert" role="alert">
          {error} <button className="link" onClick={refresh}>Retry</button>
        </div>
      )}

      {tab === 'inventory' ? (
        <InventoryTable
          items={items}
          loading={loading}
          filters={filters}
          onFiltersChange={setFilters}
          onOpen={(itemId, action) => setPanel({ kind: 'detail', itemId, action })}
        />
      ) : (
        <ReorderList items={reorder} onOpen={(itemId) => setPanel({ kind: 'detail', itemId, action: 'RECEIVE' })} />
      )}

      {panel.kind === 'detail' && (
        <ItemDrawer
          key={`${panel.itemId}-${panel.action ?? ''}`}
          itemId={panel.itemId}
          initialAction={panel.action}
          onClose={close}
          onChanged={refresh}
          onEdit={(item) => setPanel({ kind: 'form', item })}
        />
      )}

      {panel.kind === 'form' && (
        <ItemForm
          item={panel.item}
          onClose={close}
          onSaved={(saved) => {
            refresh();
            setPanel({ kind: 'detail', itemId: saved.id });
          }}
        />
      )}
    </div>
  );
}
