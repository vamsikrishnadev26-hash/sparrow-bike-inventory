import { useCallback, useEffect, useState } from 'react';
import { api, onUnauthorized, type ItemFilters } from './api';
import InventoryTable from './components/InventoryTable';
import ItemDrawer from './components/ItemDrawer';
import ItemForm from './components/ItemForm';
import LoginPage from './components/LoginPage';
import ReorderList from './components/ReorderList';
import StaffPage from './components/StaffPage';
import type { Item, MovementType, ReorderItem, User } from './types';

type Tab = 'inventory' | 'reorder' | 'staff';

/** Which panel is open: the detail drawer (optionally with a stock action preselected) or the item form. */
type Panel =
  | { kind: 'none' }
  | { kind: 'detail'; itemId: number; action?: MovementType }
  | { kind: 'form'; item?: Item };

/**
 * Root component: checks whether we're signed in, then shows either the login page or the inventory.
 * undefined = still checking, null = signed out.
 */
export default function App() {
  const [user, setUser] = useState<User | null | undefined>(undefined);

  useEffect(() => {
    onUnauthorized(() => setUser(null)); // session expired while using the app
    api.me().then(setUser).catch(() => setUser(null));
  }, []);

  async function signOut() {
    await api.logout().catch(() => undefined);
    setUser(null);
  }

  if (user === undefined) return <p className="empty">Loading…</p>;
  if (user === null) return <LoginPage onSignedIn={setUser} />;
  return <InventoryApp user={user} onSignOut={signOut} />;
}

function InventoryApp({ user, onSignOut }: { user: User; onSignOut: () => void }) {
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
        <div className="header-actions">
          <span className="muted">Signed in as <strong>{user.username}</strong> ({user.role.toLowerCase()})</span>
          <button className="btn" onClick={onSignOut}>Log out</button>
          <button className="btn primary" onClick={() => setPanel({ kind: 'form' })}>
            + New item
          </button>
        </div>
      </header>

      <nav className="tabs" role="tablist">
        <button role="tab" aria-selected={tab === 'inventory'} className={tab === 'inventory' ? 'active' : ''} onClick={() => setTab('inventory')}>
          Inventory
        </button>
        <button role="tab" aria-selected={tab === 'reorder'} className={tab === 'reorder' ? 'active' : ''} onClick={() => setTab('reorder')}>
          Reorder list {reorder.length > 0 && <span className="count">{reorder.length}</span>}
        </button>
        {user.role === 'Owner' && (
          <button role="tab" aria-selected={tab === 'staff'} className={tab === 'staff' ? 'active' : ''} onClick={() => setTab('staff')}>
            Staff
          </button>
        )}
      </nav>

      {error && (
        <div className="alert" role="alert">
          {error} <button className="link" onClick={refresh}>Retry</button>
        </div>
      )}

      {tab === 'staff' ? (
        <StaffPage currentUsername={user.username} />
      ) : tab === 'inventory' ? (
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
