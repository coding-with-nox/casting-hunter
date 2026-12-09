import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  // Fallback SPA: qualsiasi path (es. /bandi/contatti) serve index.html (dev e preview)
  appType: 'spa',
  server: {
    proxy: {
      '/api': {
        target: 'http://localhost:5050',
        changeOrigin: true,
      },
      '/health': {
        target: 'http://localhost:5050',
        changeOrigin: true,
      },
    },
  },
  build: {
    outDir: '../src/CastingRadar.Api/wwwroot',
    emptyOutDir: true,
  },
})
