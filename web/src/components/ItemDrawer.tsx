import { useEffect, useState, type FormEvent } from 'react';
import { api, ApiError } from '../api';
import { formatDateTime, formatPrice } from '../format';
import type { Item, ItemDetail, MovementType } from '../types';
import Panel from './Panel';

const ACTIONS: { type: MovementType; label: string; help: string }[] = [
  { type: 'RECEIVE', label: 'Receive', help: 'Stock arrived from a supplier.' },
  { type: 'SELL', label: 'Sell / use', help: 'Sold at the counter or used on a repair.' },
  { type: 'ADJUST', label: 'Stock count', help: 'Set the quantity to what is actually on the shelf.' },
];

const MOVEMENT_LABELS: Record<MovementType, string> = { RECEIVE: 'Received', SELL: 'Sold / used', ADJUST: 'Count adjusted' };

interface Props {
  itemId: number;
  initialAction?: MovementType;
  onClose: () => void;
  onChanged: () => void;
  onEdit: (item: Item) => void;
}

export default function ItemDrawer({ itemId, initialAction, onClose, onChanged, onEdit }: Props) {
  const [item, setItem] = useState<ItemDetail | null>(null);
  const [loadError, setLoadError] = useState('');
  const [type, setType] = useState<MovementType>(initialAction ?? 'SELL');
  const [quantity, setQuantity] = useState('1');
  const [note, setNote] = useState('');
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    api.getItem(itemId).then(setItem).catch((err) => setLoadError(err.message));
  }, [itemId]);

  // A stock count starts from the current quantity; the others start from 1.
  function selectType(next: MovementType) {
    setType(next);
    setFormError('');
    setQuantity(next === 'ADJUST' && item ? String(item.quantity) : '1');
  }

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (!item) return;

    const amount = Number(quantity);
    const min = type === 'ADJUST' ? 0 : 1;
    if (!Number.isInteger(amount) || amount < min) {
      setFormError(type === 'ADJUST' ? 'Enter the counted quantity (0 or more).' : 'Enter a whole number of 1 or more.');
      return;
    }
    if (type === 'SELL' && amount > item.quantity) {
      setFormError(`Only ${item.quantity} in stock.`);
      return;
    }
    if (type === 'ADJUST' && !note.trim()) {
      setFormError('Add a reason for the adjustment, e.g. "Monthly count" or "Damaged".');
      return;
    }

    setSaving(true);
    try {
      const updated = await api.recordMovement(item.id, { type, quantity: amount, note: note.trim() });
      setItem(updated);
      setQuantity(type === 'ADJUST' ? String(updated.quantity) : '1');
      setNote('');
      setFormError('');
      onChanged();
    } catch (err) {
      setFormError(err instanceof ApiError ? err.message : 'Could not save. Try again.');
    } finally {
      setSaving(false);
    }
  }

  if (loadError) {
    return <Panel title="Item" onClose={onClose}><p className="alert">{loadError}</p></Panel>;
  }
  if (!item) {
    return <Panel title="Item" onClose={onClose}><p className="empty">Loading…</p></Panel>;
  }

  const action = ACTIONS.find((a) => a.type === type)!;

  return (
    <Panel title={item.name} onClose={onClose}>
      <div className="summary">
        <div>
          <div className="sku">{item.sku} · {item.category} · Bin {item.location || '—'}</div>
          <div className="muted">{formatPrice(item.priceCents)} · reorder at {item.reorderLevel || 'n/a'}</div>
        </div>
        <div className={`big-qty ${item.quantity === 0 ? 'out' : item.lowStock ? 'low' : ''}`}>
          {item.quantity}
          <span>in stock</span>
        </div>
      </div>
      <button className="btn" onClick={() => onEdit(item)}>Edit details</button>

      <form className="card" onSubmit={submit} noValidate>
        <div className="segmented" role="radiogroup" aria-label="Stock action">
          {ACTIONS.map((a) => (
            <button
              type="button"
              role="radio"
              aria-checked={type === a.type}
              key={a.type}
              className={type === a.type ? 'active' : ''}
              onClick={() => selectType(a.type)}
            >
              {a.label}
            </button>
          ))}
        </div>
        <p className="muted">{action.help}</p>

        <label>
          {type === 'ADJUST' ? 'Counted quantity' : 'Quantity'}
          <input type="number" inputMode="numeric" min={type === 'ADJUST' ? 0 : 1} value={quantity} onChange={(e) => setQuantity(e.target.value)} />
        </label>
        <label>
          Note {type === 'ADJUST' ? '(required)' : '(optional)'}
          <input type="text" maxLength={200} value={note} placeholder={type === 'SELL' ? 'e.g. Repair #1042' : ''} onChange={(e) => setNote(e.target.value)} />
        </label>

        {formError && <p className="field-error" role="alert">{formError}</p>}
        <button className="btn primary" type="submit" disabled={saving}>
          {saving ? 'Saving…' : `Save ${action.label.toLowerCase()}`}
        </button>
      </form>

      <h3>History</h3>
      {item.movements.length === 0 ? (
        <p className="empty">No stock changes yet.</p>
      ) : (
        <ul className="history">
          {item.movements.map((m) => (
            <li key={m.id}>
              <span className={`change ${m.quantityChange >= 0 ? 'plus' : 'minus'}`}>
                {m.quantityChange >= 0 ? '+' : ''}{m.quantityChange}
              </span>
              <div>
                <div>{MOVEMENT_LABELS[m.type]}{m.note && ` · ${m.note}`}</div>
                <div className="muted">{formatDateTime(m.createdAt)} · by {m.createdBy} · {m.quantityAfter} after</div>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Panel>
  );
}
