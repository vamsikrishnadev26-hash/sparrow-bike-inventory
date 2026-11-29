import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    // In dev, the React app runs on Vite and forwards API calls to the Node server.
    proxy: { '/api': 'http://localhost:3000' },
  },
});
