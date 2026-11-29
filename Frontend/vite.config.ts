import { defineConfig, loadEnv } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, ".", "VITE_");

  return {
    plugins: [react()],
    // The 3D hall is one large chunk (mostly three.js). It is loaded only when the visitor
    // opens it, so the default size warning does not apply.
    build: { chunkSizeWarningLimit: 1100 },
    server: {
      port: 5173,
      // During development the API is served by the Docker gateway.
      proxy: { "/api": env.VITE_API_TARGET || "http://localhost:8080" },
    },
  };
});
