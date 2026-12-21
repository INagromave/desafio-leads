/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The API runs on :5080 (`dotnet run --project src/Leads.Api`); the dev server proxies /api to it,
// so the browser only talks to one origin, exactly like behind nginx in docker-compose.
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': process.env.API_URL ?? 'http://localhost:5080',
    },
  },
  test: {
    environment: 'jsdom',
    // Card dates render in the browser's zone: pin it so assertions are stable anywhere.
    env: { TZ: 'UTC' },
    setupFiles: ['./src/test/setup.ts'],
    restoreMocks: true,
  },
})
