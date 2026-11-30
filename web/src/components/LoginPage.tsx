import { useState, type FormEvent } from 'react';
import { api, ApiError } from '../api';
import type { User } from '../types';

interface Props {
  onSignedIn: (user: User) => void;
}

export default function LoginPage({ onSignedIn }: Props) {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (!username.trim() || !password) {
      setError('Enter your username and password.');
      return;
    }
    setSaving(true);
    setError('');
    try {
      onSignedIn(await api.login(username.trim(), password));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not sign in. Try again.');
      setPassword('');
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="login-wrap">
      <form className="login-card" onSubmit={submit} noValidate>
        <h1>Sparrow Cycles</h1>
        <p className="subtitle">Sign in to manage inventory</p>

        <label>
          Username
          <input value={username} onChange={(e) => setUsername(e.target.value)} autoComplete="username" autoFocus />
        </label>
        <label>
          Password
          <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="current-password" />
        </label>

        {error && <p className="alert" role="alert">{error}</p>}
        <button className="btn primary" type="submit" disabled={saving}>
          {saving ? 'Signing in…' : 'Sign in'}
        </button>
        <p className="muted">
          Demo accounts: <code>owner</code> / <code>owner123</code> (can manage staff),{' '}
          <code>staff</code> / <code>bike123</code>
        </p>
      </form>
    </div>
  );
}
