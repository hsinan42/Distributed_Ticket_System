import { defineConfig, loadEnv } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, ".", "VITE_");

  return {
    plugins: [react()],
    server: {
      port: 5173,
      // During development the API is served by the Docker gateway.
      proxy: { "/api": env.VITE_API_TARGET || "http://localhost:8080" },
    },
  };
});
