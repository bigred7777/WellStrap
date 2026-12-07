import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

// The app is served by the ASP.NET Core host under /app, from the host's
// wwwroot/app folder. There is no separate dev server: `npm run dev` rebuilds
// into that folder on every change, and you browse the host site itself, so
// sign-in stays on one origin.
export default defineConfig({
  base: '/app/',
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: { '@': path.resolve(import.meta.dirname, './src') },
  },
  build: {
    outDir: '../src/WellheadDynamics.WellStrap.HttpApi.Host/wwwroot/app',
    emptyOutDir: true,
  },
  test: {
    environment: 'jsdom',
    environmentOptions: { jsdom: { url: 'https://acme.wellstrap.test/app/' } },
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
})
