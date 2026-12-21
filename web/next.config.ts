import type { NextConfig } from "next";

const shared: NextConfig = {
  trailingSlash: true,
  turbopack: { root: import.meta.dirname },
  // "next dev" must not write extra files into the repository.
  agentRules: false,
  experimental: { agentUpgrade: false },
};

/** Built to static files that the API serves (src/CertVerify.Api/Site). "next dev" passes API calls to a local API. */
const config: NextConfig =
  process.env.NODE_ENV === "development"
    ? {
        ...shared,
        skipTrailingSlashRedirect: true,
        rewrites: async () => [
          { source: "/api/:path*", destination: `${process.env.API_URL ?? "http://localhost:5283"}/api/:path*` },
          { source: "/v/:token", destination: "/v/" },
        ],
      }
    : { ...shared, output: "export" };

export default config;
