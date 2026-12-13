import { fileURLToPath, URL } from 'node:url'
import fs from 'node:fs'
import { defineConfig, loadEnv, type Plugin } from 'vite'
import vue from '@vitejs/plugin-vue'
import vueDevTools from 'vite-plugin-vue-devtools'
import { readFileSync } from 'node:fs'
import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'

function runtimeConfig(mode: string) {
  const file = path.resolve(__dirname, `config/config.${mode}.json`)
  if (!fs.existsSync(file)) {
    throw new Error(`Missing config file ${file} for mode "${mode}"`)
  }
  return {
    name: 'runtime-config',
    // npm run dev writes the config to ./config.json (dev)
    configureServer(server: any) {
      server.middlewares.use('/config.json', (_req: any, res: any) => {
        res.setHeader('Content-Type', 'application/json')
        res.end(fs.readFileSync(file))
      })
    },
    // npm run build: writes the config on ./dist/config.json
    generateBundle(this: any) {
      this.emitFile({
        type: 'asset',
        fileName: 'config.json',
        source: fs.readFileSync(file, 'utf-8'),
      })
    },
  }
}

// Google's Noto emoji images (Apache 2.0), from emoji-datasource-google. Drawing emojis with
// the system color font is slow on Windows, images are not.
// npm run dev serves them from node_modules; npm run build copies them to dist/emoji
// Same value as EMOJI_IMAGES_PATH in src/services/emoji/emojiAssets.ts. It is not imported:
// vite watches the files the config imports, and on Windows that kept restarting the server
const EMOJI_IMAGES_PATH = '/emoji'

function emojiImages(): Plugin {
  const imagesFolder = path.resolve(__dirname, 'node_modules/emoji-datasource-google/img/google/64')
  const prefix = `${EMOJI_IMAGES_PATH}/`
  return {
    name: 'emoji-images',
    configureServer(server) {
      server.middlewares.use((req, res, next) => {
        const url = req.url ?? ''
        if (!url.startsWith(prefix)) return next()
        const fileName = path.basename(url.slice(prefix.length).split('?')[0] ?? '')
        const file = path.join(imagesFolder, fileName)
        if (!fileName.endsWith('.png') || !fs.existsSync(file)) {
          res.statusCode = 404
          return res.end()
        }
        res.setHeader('Content-Type', 'image/png')
        res.setHeader('Cache-Control', 'public, max-age=86400')
        res.end(fs.readFileSync(file))
      })
    },
    // Every image is copied, not only the ones in the picker: messages can have emojis with
    // skin tones or other variants pasted from elsewhere. Only the ones shown are downloaded
    generateBundle() {
      for (const fileName of fs.readdirSync(imagesFolder)) {
        if (!fileName.endsWith('.png')) continue
        this.emitFile({
          type: 'asset',
          fileName: `${EMOJI_IMAGES_PATH.slice(1)}/${fileName}`,
          source: fs.readFileSync(path.join(imagesFolder, fileName)),
        })
      }
    },
  }
}

// https://vite.dev/config/
export default defineConfig(({ mode, command }) => {
  const env = loadEnv(mode, process.cwd(), '')

  const https =
    command === 'serve' && !process.env.VITEST
      ? {
          cert: readFileSync(env.TLS_CERT ?? '../certs/cert.pem'),
          key: readFileSync(env.TLS_KEY ?? '../certs/key.pem'),
        }
      : undefined

  const proxy = {
    '/api': {
      target: env.VITE_API_PROXY_TARGET ?? 'https://localhost:8443',
      changeOrigin: true,
      secure: false,
    },
    '/ws': {
      target: env.VITE_API_PROXY_TARGET ?? 'https://localhost:8443',
      changeOrigin: true,
      ws: true,
      secure: false,
    },
  }
  return {
    plugins: [vue(), vueDevTools(), runtimeConfig(mode), emojiImages(), tailwindcss()],
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
    },
    build: {
      sourcemap: mode === 'test',
      minify: mode !== 'test',
    },
    server: { https, proxy, port: 5173, strictPort: true },
    preview: { https, proxy, port: 5173, strictPort: true },
    test: {
      coverage: {
        provider: 'v8', // or 'istanbul'
        reporter: ['lcov', 'text'],
        reportsDirectory: './coverage/vitest',
        exclude: [
          'coverage/**',
          'dist/**',
          '**/node_modules/**',

          // e2e folder
          'e2e/**',

          // test files themselves
          '**/*.test.ts',
          '**/*.test.tsx',
          '**/*.spec.ts',
          '**/*.spec.tsx',
          '**/__tests__/**',

          // common extras worth excluding too
          '**/*.d.ts',
          '**/*.config.ts',
          '**/mocks/**',
        ],
      },
    },
  }
})
