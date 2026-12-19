import {defineConfig} from 'vite';
import react from '@vitejs/plugin-react';

declare const process: {env: Record<string, string | undefined>};

const requestedPort = process.env.BF_STUDIO_API_PORT ?? '5070';
if (!/^\d{1,5}$/.test(requestedPort) || Number(requestedPort) < 1 || Number(requestedPort) > 65535) {
  throw new Error('BF_STUDIO_API_PORT must be a local TCP port');
}
const target = 'http://127.0.0.1:' + requestedPort;

export default defineConfig({
  plugins: [react()],
  build: {
    rollupOptions: {
      output: {
        manualChunks(id) {
          if (id.includes('node_modules/three/')) return 'vendor-three';
          if (id.includes('node_modules/@xyflow/') || id.includes('node_modules/d3-')) return 'vendor-xyflow';
          if (id.includes('node_modules/driver.js/')) return 'vendor-driver';
          if (id.includes('node_modules/react/') || id.includes('node_modules/react-dom/')) return 'vendor-react';
          return undefined;
        },
      },
    },
  },
  server: {
    port: 5173,
    proxy: {
      '/api/auth/': {
        target,
        proxyTimeout: 10_000,
        configure(proxy) {
          const timedOut = new WeakSet<object>();
          // Vite installs its generic 500 handler after configure; write only if no response has started.
          proxy.on('error', (error, request, response) => {
            if (!response || !('writeHead' in response) || response.headersSent || response.writableEnded) return;
            const code = "code" in error ? error.code : undefined;
            const status = timedOut.has(request) || code === 'ETIMEDOUT' || code === 'ESOCKETTIMEDOUT' ? 504 : 503;
            response.writeHead(status, {'Content-Type':'application/problem+json', 'Cache-Control':'no-store'});
            response.end(JSON.stringify({type:'about:blank', title:status === 504 ? 'Gateway Timeout' : 'Service Unavailable',
              status, code:'SERVICE_UNAVAILABLE'}));
          });
          proxy.on('proxyReq', (upstream, request) => {
            if (!request.url?.startsWith('/api/auth/')) return;
            upstream.setTimeout(10_000, () => {
              // http-proxy can normalize upstream.destroy() to ECONNRESET.
              timedOut.add(request);
              upstream.destroy();
            });
          });
        },
      },
      '/api': target,
      '/health': target,
    },
  },
});
