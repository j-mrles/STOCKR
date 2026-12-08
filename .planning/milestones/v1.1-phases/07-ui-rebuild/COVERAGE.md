# Phase 7 API Coverage

No external API integration: frontend-only restyle of the Angular app plus Playwright test tooling; existing STOCKR API calls are unchanged.

The only new client-side call is the read-only `NewsService.getLatestNews(3)` on Home (an existing service method and endpoint, allowed by UI-SPEC Behavior Rule 4). Every STOCKR endpoint named in the Phase 7 plans is mocked in `tests/helpers/mock-api.ts` for tests; no service under `frontend/src/app/core/` changes.
