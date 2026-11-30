import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { api, ApiError } from '../api';
import type { FieldErrors, Role, StaffUser } from '../types';

interface Props {
  currentUsername: string;
}

/** Owner only: add people, deactivate those who leave, reset forgotten passwords. */
export default function StaffPage({ currentUsername }: Props) {
  const [users, setUsers] = useState<StaffUser[]>([]);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  // Add-person form
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState<Role>('Staff');
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});

  // Inline password reset
  const [resettingId, setResettingId] = useState<number | null>(null);
  const [newPassword, setNewPassword] = useState('');

  const load = useCallback(async () => {
    try {
      setUsers(await api.listUsers());
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not load staff');
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  // Runs an action, shows success or the server's error, then reloads the list.
  async function run(action: () => Promise<unknown>, success: string) {
    setError('');
    setMessage('');
    try {
      await action();
      setMessage(success);
      await load();
      return true;
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Something went wrong');
      if (err instanceof ApiError) setFieldErrors(err.fields);
      return false;
    }
  }

  async function addPerson(e: FormEvent) {
    e.preventDefault();
    setFieldErrors({});
    const ok = await run(() => api.createUser(username.trim(), password, role), `Added ${username.trim()}.`);
    if (ok) {
      setUsername('');
      setPassword('');
      setRole('Staff');
    }
  }

  async function savePassword(user: StaffUser) {
    const ok = await run(() => api.resetPassword(user.id, newPassword), `Password changed for ${user.username}. They've been signed out.`);
    if (ok) {
      setResettingId(null);
      setNewPassword('');
    }
  }

  return (
    <section className="staff">
      <p className="muted">
        Everyone has their own sign-in, and the history shows who made each change. When someone leaves, deactivate
        them: they're signed out straight away and can't sign in again.
      </p>

      {error && <p className="alert" role="alert">{error}</p>}
      {message && <p className="success" role="status">{message}</p>}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Username</th>
              <th>Role</th>
              <th>Status</th>
              <th aria-label="Actions" />
            </tr>
          </thead>
          <tbody>
            {users.map((u) => {
              const isMe = u.username.toLowerCase() === currentUsername.toLowerCase();
              return (
                <tr key={u.id}>
                  <td className="item-name">{u.username}{isMe && <span className="muted"> (you)</span>}</td>
                  <td>{u.role}</td>
                  <td>
                    <span className={`status ${u.isActive ? 'active' : 'inactive'}`}>{u.isActive ? 'Active' : 'Deactivated'}</span>
                  </td>
                  <td className="actions">
                    {resettingId === u.id ? (
                      <span className="inline-form">
                        <input
                          type="password"
                          placeholder="New password"
                          aria-label={`New password for ${u.username}`}
                          value={newPassword}
                          onChange={(e) => setNewPassword(e.target.value)}
                        />
                        <button className="btn small primary" onClick={() => savePassword(u)}>Save</button>
                        <button className="btn small" onClick={() => setResettingId(null)}>Cancel</button>
                      </span>
                    ) : (
                      <>
                        <button className="btn small" onClick={() => { setResettingId(u.id); setNewPassword(''); }}>
                          Reset password
                        </button>
                        {!isMe && (u.isActive ? (
                          <button className="btn small danger" onClick={() => run(() => api.deactivateUser(u.id), `${u.username} has been deactivated and signed out.`)}>
                            Deactivate
                          </button>
                        ) : (
                          <button className="btn small" onClick={() => run(() => api.activateUser(u.id), `${u.username} can sign in again.`)}>
                            Activate
                          </button>
                        ))}
                      </>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      <form className="card add-person" onSubmit={addPerson} noValidate>
        <h3>Add a person</h3>
        <div className="row three">
          <label>
            Username
            <input value={username} onChange={(e) => setUsername(e.target.value)} placeholder="e.g. ravi" />
            {fieldErrors.username && <span className="field-error">{fieldErrors.username}</span>}
          </label>
          <label>
            Password
            <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} placeholder="At least 6 characters" />
            {fieldErrors.password && <span className="field-error">{fieldErrors.password}</span>}
          </label>
          <label>
            Role
            <select value={role} onChange={(e) => setRole(e.target.value as Role)}>
              <option value="Staff">Staff</option>
              <option value="Owner">Owner</option>
            </select>
          </label>
        </div>
        <div className="form-actions">
          <button className="btn primary" type="submit">Add person</button>
        </div>
      </form>
    </section>
  );
}
