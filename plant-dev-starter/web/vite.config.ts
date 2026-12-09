import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// API_URL is where the dev server forwards /api and /health calls.
//   - In Docker Compose (dev override) it is http://api:8080
//   - In the dev container or on your host it defaults to http://localhost:5000
const apiUrl = process.env.API_URL ?? 'http://localhost:5000'

export default defineConfig({
  plugins: [react()],
  server: {
    host: '0.0.0.0',
    port: 5173,
    strictPort: true,
    // Polling makes file watching reliable on Docker bind mounts (Mac/Windows).
    watch: { usePolling: process.env.CHOKIDAR_USEPOLLING === 'true', interval: 1000 },
    proxy: {
      '/api': { target: apiUrl, changeOrigin: true },
      '/health': { target: apiUrl, changeOrigin: true },
    },
  },
})
