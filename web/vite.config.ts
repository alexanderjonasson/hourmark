import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  // The API serves the built files, so the page and the API share one address and the cookie works.
  build: { outDir: '../src/Api/wwwroot', emptyOutDir: true },
  server: { proxy: { '/api': 'http://localhost:5278' } },
})
