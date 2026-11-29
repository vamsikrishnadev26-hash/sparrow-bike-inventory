import { useState, type FormEvent } from 'react';
import { api, ApiError } from '../api';
import { dollarsToCents } from '../format';
import type { Category, FieldErrors, Item, ItemInput } from '../types';
import { CATEGORIES } from './InventoryTable';
import Panel from './Panel';

interface Props {
  item?: Item; // present when editing
  onClose: () => void;
  onSaved: (item: Item) => void;
}

/** Client-side checks mirror the server's so staff get instant feedback; the server still validates. */
function validate(values: { sku: string; name: string; price: string; reorderLevel: string; quantity: string }, isCreate: boolean) {
  const errors: FieldErrors = {};
  if (!values.sku.trim()) errors.sku = 'SKU is required';
  else if (!/^[A-Za-z0-9-]{1,32}$/.test(values.sku.trim())) errors.sku = 'Letters, numbers and dashes only (max 32)';
  if (!values.name.trim()) errors.name = 'Name is required';
  if (Number.isNaN(dollarsToCents(values.price))) errors.priceCents = 'Enter a price like 12.99';
  if (!/^\d+$/.test(values.reorderLevel)) errors.reorderLevel = 'Whole number, 0 or more';
  if (isCreate && !/^\d+$/.test(values.quantity)) errors.quantity = 'Whole number, 0 or more';
  return errors;
}

export default function ItemForm({ item, onClose, onSaved }: Props) {
  const isCreate = !item;
  const [values, setValues] = useState({
    sku: item?.sku ?? '',
    name: item?.name ?? '',
    category: (item?.category ?? 'Parts') as Category,
    location: item?.location ?? '',
    price: item ? (item.priceCents / 100).toFixed(2) : '',
    reorderLevel: String(item?.reorderLevel ?? 0),
    quantity: '0',
  });
  const [errors, setErrors] = useState<FieldErrors>({});
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);

  const set = (field: keyof typeof values) => (e: { target: { value: string } }) =>
    setValues((v) => ({ ...v, [field]: e.target.value }));

  async function submit(e: FormEvent) {
    e.preventDefault();
    const clientErrors = validate(values, isCreate);
    setErrors(clientErrors);
    setFormError('');
    if (Object.keys(clientErrors).length > 0) return;

    const input: ItemInput = {
      sku: values.sku.trim(),
      name: values.name.trim(),
      category: values.category,
      location: values.location.trim(),
      priceCents: dollarsToCents(values.price),
      reorderLevel: Number(values.reorderLevel),
      ...(isCreate && { quantity: Number(values.quantity) }),
    };

    setSaving(true);
    try {
      onSaved(isCreate ? await api.createItem(input) : await api.updateItem(item.id, input));
    } catch (err) {
      if (err instanceof ApiError) {
        setErrors(err.fields);
        setFormError(err.status === 409 ? err.message : Object.keys(err.fields).length ? '' : err.message);
      } else {
        setFormError('Could not save. Try again.');
      }
    } finally {
      setSaving(false);
    }
  }

  const field = (name: string) => errors[name] && <span className="field-error">{errors[name]}</span>;

  return (
    <Panel title={isCreate ? 'New item' : `Edit ${item.name}`} onClose={onClose}>
      <form className="form" onSubmit={submit} noValidate>
        <label>
          Name
          <input value={values.name} onChange={set('name')} autoFocus placeholder="e.g. Inner tube 700x25c" />
          {field('name')}
        </label>
        <div className="row">
          <label>
            SKU
            <input value={values.sku} onChange={set('sku')} placeholder="e.g. TUB-700-25" />
            {field('sku')}
          </label>
          <label>
            Category
            <select value={values.category} onChange={set('category')}>
              {CATEGORIES.map((c) => <option key={c}>{c}</option>)}
            </select>
            {field('category')}
          </label>
        </div>
        <div className="row">
          <label>
            Price (CAD)
            <input inputMode="decimal" value={values.price} onChange={set('price')} placeholder="0.00" />
            {field('priceCents')}
          </label>
          <label>
            Bin / shelf
            <input value={values.location} onChange={set('location')} placeholder="e.g. A1" />
            {field('location')}
          </label>
        </div>
        <div className="row">
          <label>
            Reorder at
            <input inputMode="numeric" value={values.reorderLevel} onChange={set('reorderLevel')} />
            <span className="muted">Flag as low when stock drops to this. 0 = don't track.</span>
            {field('reorderLevel')}
          </label>
          {isCreate && (
            <label>
              Opening stock
              <input inputMode="numeric" value={values.quantity} onChange={set('quantity')} />
              {field('quantity')}
            </label>
          )}
        </div>
        {!isCreate && <p className="muted">To change the quantity, use Receive, Sell or Stock count on the item.</p>}

        {formError && <p className="alert" role="alert">{formError}</p>}
        <div className="form-actions">
          <button type="button" className="btn" onClick={onClose}>Cancel</button>
          <button type="submit" className="btn primary" disabled={saving}>
            {saving ? 'Saving…' : isCreate ? 'Add item' : 'Save changes'}
          </button>
        </div>
      </form>
    </Panel>
  );
}
