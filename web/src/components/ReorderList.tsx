import type { ReorderItem } from '../types';

interface Props {
  items: ReorderItem[];
  onOpen: (itemId: number) => void;
}

export default function ReorderList({ items, onOpen }: Props) {
  if (items.length === 0) {
    return <p className="empty">Everything is above its reorder level. Nothing to order.</p>;
  }

  return (
    <section>
      <p className="muted">
        {items.length} item{items.length === 1 ? '' : 's'} at or below the reorder level, most urgent first.
        Suggested quantities bring each item back to twice its reorder level.
      </p>
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Item</th>
              <th className="num">In stock</th>
              <th className="num">Reorder at</th>
              <th className="num">Suggested order</th>
              <th aria-label="Actions" />
            </tr>
          </thead>
          <tbody>
            {items.map((item) => (
              <tr key={item.id}>
                <td>
                  <div className="item-name">{item.name}</div>
                  <div className="sku">{item.sku} · {item.location || 'no bin'}</div>
                </td>
                <td className="num"><span className={`qty ${item.quantity === 0 ? 'out' : 'low'}`}>{item.quantity}</span></td>
                <td className="num">{item.reorderLevel}</td>
                <td className="num strong">{item.suggestedOrder}</td>
                <td className="actions">
                  <button className="btn small" onClick={() => onOpen(item.id)}>Receive delivery</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}
