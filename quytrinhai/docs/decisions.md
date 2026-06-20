# Architecture Decision Log

| # | Decision | Rationale |
|---|---|---|
| 1 | .NET 10 instead of .NET 8 | Developer has .NET 10 SDK installed locally |
| 2 | Local PostgreSQL instead of Neon | Developer has Postgres + pgAdmin4 installed; avoids cloud signup for Phase 1 |
| 3 | react-router-dom instead of TanStack Router | Simpler setup for Phase 1; TanStack Router can be adopted in Phase 2 |
| 4 | Hardcoded userId in Phase 1 | JWT auth deferred to Phase 2; keeps streaming endpoint simple while learning AI patterns |
| 5 | `@tailwindcss/vite` plugin (Tailwind v4) | Ships with Vite plugin instead of PostCSS config; zero-config |
| 6 | `LoadDotEnv` helper in Program.cs | Avoids dotenv NuGet dep; loads `.env.local` at startup by walking up from bin dir |
