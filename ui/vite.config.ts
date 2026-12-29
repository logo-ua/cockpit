import { svelte } from '@sveltejs/vite-plugin-svelte'
import { defineConfig } from 'vite'

// The page lies in the folder of the program next to the panel itself: web/settings.
export default defineConfig(({ mode }) => ({
  base: './',
  plugins: [svelte()],
  clearScreen: false,
  server: { port: 5204, strictPort: true },
  define: { __DEMO__: JSON.stringify(mode === 'demo') },
  build: {
    target: 'chrome111',
    outDir: mode === 'demo' ? 'dist-demo' : '../web/settings',
    emptyOutDir: true,
    assetsInlineLimit: 0,
  },
}))
