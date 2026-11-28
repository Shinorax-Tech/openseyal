import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import { fileURLToPath } from 'node:url';

// https://vite.dev/config/
export default defineConfig(({ command, mode }) => {
  if (command === 'build') {
    const env = loadEnv(mode, process.cwd(), 'VITE_');
    for (const name of ['VITE_CLERK_PUBLISHABLE_KEY']) {
      if (!env[name]?.trim()) throw new Error(`${name} is required to build the app.`);
    }
    if (env.VITE_API_URL?.trim()) {
      const apiUrl = new URL(env.VITE_API_URL);
      if (!['http:', 'https:'].includes(apiUrl.protocol)) {
        throw new Error('VITE_API_URL must be an HTTP or HTTPS URL.');
      }
    }
  }

  return {
    plugins: [react(), tailwindcss()],
    build: {
      rolldownOptions: {
        output: {
          strictExecutionOrder: true,
          codeSplitting: {
            minSize: 10_000,
            groups: [
              {
                name: 'vendor-react',
                test: /node_modules[\\/](react|react-dom|scheduler)[\\/]/,
                priority: 30,
              },
              {
                name: 'vendor-clerk',
                test: /node_modules[\\/]@clerk[\\/]/,
                priority: 25,
              },
              {
                name: 'vendor-query',
                test: /node_modules[\\/](@tanstack|axios)[\\/]/,
                priority: 20,
              },
              {
                name: 'vendor',
                test: /node_modules[\\/]/,
                minShareCount: 2,
                minSize: 20_000,
                maxSize: 350_000,
                priority: 10,
              },
            ],
          },
        },
      },
    },
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
    },
  };
});
