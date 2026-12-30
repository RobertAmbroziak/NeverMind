import { readFileSync, writeFileSync, existsSync } from "node:fs";
import { resolve } from "node:path";
import { defineConfig, loadEnv, type Plugin } from "vite";
import react from "@vitejs/plugin-react";
import { VitePWA } from "vite-plugin-pwa";

const LEGAL_PAGES = ["privacy.html", "terms.html", "data-deletion.html"];

function escapeHtml(value: string): string {
  return value.replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c] ?? c);
}

/**
 * Fills {{PUBLIC_OPERATOR_NAME}}, {{PUBLIC_CONTACT_EMAIL}} and {{PUBLIC_HOSTING_PROVIDER}} in the static legal pages (public/*.html) after the build,
 * from VITE_OPERATOR_NAME, VITE_CONTACT_EMAIL and VITE_HOSTING_PROVIDER. In CI a missing value fails the build; locally it only warns.
 */
function legalPlaceholders(env: Record<string, string>): Plugin {
  let outDir = "dist";
  return {
    name: "nevermind-legal-placeholders",
    apply: "build",
    configResolved(config) {
      outDir = resolve(config.root, config.build.outDir);
    },
    closeBundle() {
      const operator = env.VITE_OPERATOR_NAME?.trim() ?? "";
      const email = env.VITE_CONTACT_EMAIL?.trim() ?? "";
      const hosting = env.VITE_HOSTING_PROVIDER?.trim() ?? "";
      if (!operator || !email || !hosting) {
        const message = "VITE_OPERATOR_NAME, VITE_CONTACT_EMAIL and VITE_HOSTING_PROVIDER must be set to publish the legal pages.";
        if (process.env.CI === "true") throw new Error(message);
        this.warn(`${message} The pages keep their placeholders in this local build.`);
        return;
      }
      for (const page of LEGAL_PAGES) {
        const file = resolve(outDir, page);
        if (!existsSync(file)) continue;
        const html = readFileSync(file, "utf-8")
          .replaceAll("{{PUBLIC_OPERATOR_NAME}}", escapeHtml(operator))
          .replaceAll("{{PUBLIC_CONTACT_EMAIL}}", escapeHtml(email))
          .replaceAll("{{PUBLIC_HOSTING_PROVIDER}}", escapeHtml(hosting));
        writeFileSync(file, html);
      }
    },
  };
}

export default defineConfig(({ mode }) => {
  // Reads .env files and the process environment (VITE_*). Nothing secret belongs here.
  const env = loadEnv(mode, process.cwd(), "");
  const apiTarget = env.VITE_DEV_API_PROXY || "http://localhost:5240";

  return {
    plugins: [
      react(),
      legalPlaceholders(env),
      VitePWA({
        strategies: "injectManifest",
        srcDir: "src",
        filename: "sw.ts",
        registerType: "autoUpdate",
        manifest: {
          id: "/",
          name: "NeverMind",
          short_name: "NeverMind",
          description: "Przypomnienia, płatności i zadania w jednym miejscu.",
          lang: "pl",
          start_url: "/",
          scope: "/",
          display: "standalone",
          background_color: "#0e0f0e",
          theme_color: "#0e0f0e",
          icons: [
            { src: "icons/icon-192.png", sizes: "192x192", type: "image/png" },
            { src: "icons/icon-512.png", sizes: "512x512", type: "image/png" },
            { src: "icons/icon-maskable.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
          ],
        },
        injectManifest: {
          globPatterns: ["**/*.{js,css,html,png,svg,webp,ico}"],
          // Legal pages get their operator details after the bundle is written, so they are not precached.
          globIgnores: ["privacy.html", "terms.html", "data-deletion.html", "legal.js", "legal.css"],
        },
        // Push notifications need the service worker also in development.
        devOptions: { enabled: true, type: "module" },
      }),
    ],
    server: {
      port: 5180,
      proxy: {
        // Same-origin in development, so the httpOnly refresh cookie behaves like in production.
        // changeOrigin: the API must see its own host (localhost:5240) to build the OAuth redirect_uri.
        "/api": { target: apiTarget, changeOrigin: true, secure: false },
      },
    },
    preview: {
      port: 4180,
      proxy: {
        "/api": { target: apiTarget, changeOrigin: false, secure: false },
      },
    },
  };
});
