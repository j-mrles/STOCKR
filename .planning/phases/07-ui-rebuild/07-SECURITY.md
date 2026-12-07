---
phase: "7"
slug: "ui-rebuild"
status: verified
# threats_open = count of OPEN threats at or above workflow.security_block_on severity (the blocking gate)
threats_open: 0
asvs_level: 1
created: "2026-12-07"
---

# Phase 7 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail. Register taken from the `<threat_model>` blocks of 07-01 to 07-16 (authored at plan time). Verified at ASVS L1 (grep depth), block_on: high.

---

## Trust Boundaries

| Boundary | Description | Data Crossing |
|----------|-------------|---------------|
| Playwright browser → API hosts | Test traffic must never reach localhost:5100 or the production API (approve places a real Robinhood order) | Order requests (high) |
| Browser → Google Fonts CDN | Third-party stylesheet and woff2 loaded on every page | Public font assets (low) |
| Working tree → git remote | Test artifacts could be committed and pushed | Screenshots, fixture data (low) |
| User input / API text → template | Search queries, reasoning, error messages, news titles, Robinhood data rendered | Untrusted text (medium) |
| App → external sites | `target="_blank"` links (footer, news) | Window opener reference (low) |
| npm registry → repo | `@axe-core/playwright` added to root devDependencies | Third-party code (high) |
| User gesture → order API | Approve/Confirm and Trading proposal Approve place real orders | Brokerage orders (high) |
| User credentials → auth / Robinhood API | Login, Register, Settings Robinhood sign-in | Credentials (medium) |
| Branch → main / deploy preview → production API | Merge deploys; an allow-listed preview origin could place real orders | Release, orders (high) |
| Browser → STOCKR API `/api/prices/batch` | Chart history GETs; repeated requests load Render | Public price data (low) |
| CSS `local()` → OS font store | Fallback faces probe Arial by name | Font presence (low) |

---

## Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation | Status |
|-----------|----------|-----------|----------|-------------|------------|--------|
| T-07-01 | Tampering | tests/helpers/mock-api.ts | high | mitigate | Prod host and unhandled non-GET aborted and pushed to `state.unexpected` (mock-api.ts:356-357, 442-449); specs assert empty | closed |
| T-07-02 | Information disclosure | screenshots / test output | low | mitigate | `.gitignore:57-59` (test-results/, playwright-report/, tests/screenshots/), `git check-ignore` verified | closed |
| T-07-03 | Tampering | index.html Google Fonts link | low | accept | See Accepted Risks AR-01 | closed |
| T-07-04 | Tampering (XSS) | app.component.html search no-match row | medium | mitigate | No `innerHTML` / `bypassSecurityTrust*` anywhere in frontend/src/app (grep empty) | closed |
| T-07-05 | Spoofing (tabnabbing) | footer GalaxyLabs link | low | mitigate | All 4 `target="_blank"` links carry `rel="noopener"`; `shell footer` test | closed |
| T-07-06 | Denial of service (mis-tap) | Logout/Settings in account menu | low | accept | See AR-02 | closed |
| T-07-07 | Denial of service | root package.json | medium | mitigate | Root scripts contain only `test` (no `build`); netlify.toml and frontend package files unchanged vs main | closed |
| T-07-08 | Elevation of privilege | deck Approve/Confirm flow | high | mitigate | `confirmAction` (signal-deck.component.ts:164) is the only order path; Confirm `[disabled]` while submitting (html:194); signal-deck.spec request-count tests green | closed |
| T-07-09 | Tampering (accidental trigger) | deck input handling | high | mitigate | No HostListener / key / touch / pointer bindings in shared/signal-deck (grep empty) | closed |
| T-07-10 | Tampering (XSS) | reasoning / error rendering | medium | mitigate | Interpolation only; no `innerHTML` in deck files | closed |
| T-07-11 | Repudiation | failed reject alert | low | mitigate | Re-homed `actionError` alert, tested in signal-deck.spec | closed |
| T-07-12 | Tampering (mis-tap) | sticky phone action row | medium | mitigate | Bounding-box tests at 360x640 / 390x844 green | closed |
| T-07-13 | Tampering (accidental trigger) | deck keyboard / gestures | high | mitigate | Keyboard, drag and motion tests record no request; green 2026-12-07 | closed |
| T-07-14 | Elevation of privilege | Home deck embed | high | mitigate | Same SignalDeckComponent; `home approve…` zero-before-Confirm test green | closed |
| T-07-15 | Spoofing (tabnabbing) | Latest news links | low | mitigate | `rel="noopener"` present, asserted per card | closed |
| T-07-16 | Tampering (XSS) | news titles, modal no-match | medium | mitigate | `{{ }}` and `[href]` only; no HTML binding | closed |
| T-07-17 | Information disclosure | login/register forms | low | mitigate | Component TS untouched; mocked endpoints, fake credentials | closed |
| T-07-18 | Spoofing (misleading content) | landing sample card | low | mitigate | figcaption "Sample card for illustration. Not a recommendation." (landing.component.html:73) | closed |
| T-07-19 | Tampering (XSS) | portfolio / analytics | low | mitigate | Interpolation and pipes only | closed |
| T-07-20 | Spoofing (tabnabbing) | News `.article-link` | low | mitigate | No `_blank` link lacks `noopener` (grep empty) | closed |
| T-07-21 | Elevation of privilege | Trading proposal Approve | high | mitigate | Trading TS untouched; tests never click Approve, assert `unexpected` empty | closed |
| T-07-22 | Information disclosure | Settings Robinhood sign-in | medium | mitigate | Settings TS untouched; mocked endpoints with fake credentials | closed |
| T-07-23 | Denial of service (mis-tap) | Disconnect button | low | accept | See AR-03 | closed |
| T-07-24 | Elevation of privilege | tests/review.spec.ts | high | mitigate | Approve fulfilled locally with `REVIEW-ONLY-0001` (review.spec.ts:38); shared mock-api aborts prod host / non-GET | closed |
| T-07-25 | Elevation of privilege | Netlify deploy preview | high | mitigate | PR #43 body forbids adding preview origin to `ALLOWED_ORIGINS`; logged-out review only (07-11-SUMMARY) | closed |
| T-07-26 | Information disclosure | git push | low | mitigate | Clean-tree check and gitignored artifacts before push (07-11-SUMMARY) | closed |
| T-07-27 | Tampering (unreviewed release) | merge to main | high | mitigate | Blocking-human "merge" decision 2026-12-04; two-parent merge commit `fc2f0e1a` (07-12-SUMMARY) | closed |
| T-07-28 | Elevation of privilege | preview + Render CORS | high | mitigate | Logged-out-only preview review; ALLOWED_ORIGINS untouched (07-12-SUMMARY) | closed |
| T-07-29 | Denial of service | StockChartComponent.loadAll() | low | mitigate | `loadSub?.unsubscribe()` cancels in-flight load (stock-chart.component.ts:111, 189); identical-input skip; batch-count tests green | closed |
| T-07-30 | Information disclosure | `data-series-*` attributes | low | accept | See AR-04 | closed |
| T-07-31 | Tampering | settings-chart.spec overrides | low | mitigate | GET-only overrides; `state.unexpected` asserted empty | closed |
| T-07-32 | Spoofing (mis-tap) | `.action-row` vs raised circle | medium | mitigate | Row-clearance and elementFromPoint tests green | closed |
| T-07-33 | Denial of service | raised circle overflow | low | mitigate | Hit test 4px below circle top resolves to /approvals link; green | closed |
| T-07-34 | Information disclosure (fingerprinting) | `local('Arial')` faces | low | accept | See AR-05 | closed |
| T-07-35 | Tampering | Google Fonts delivery | low | accept | See AR-06 | closed |
| T-07-36 | Denial of service | fallback faces without Arial | low | mitigate | Face fails to load, stack continues to system-ui; font-fallback.spec skips with stated reason | closed |
| T-07-37 | Denial of service | loadAll() catchError reset | low | mitigate | Reset only re-opens the ngOnChanges gate (stock-chart.component.ts:217-219), no timer; WR-02 test pins 2 requests | closed |
| T-07-38 | Tampering | `DELETE /api/watchlist/NVDA` override | low | mitigate | Fulfilled locally; `unexpected` asserted empty | closed |
| T-07-SC | Tampering | npm installs | high | mitigate | Only `@axe-core/playwright` added, exact pin `4.14.0` behind blocking-human gate (07-03); no other plan added a package | closed |

*Status: open · closed · open — below high threshold (non-blocking)*
*Severity: critical > high > medium > low — only open threats at or above workflow.security_block_on count toward threats_open*
*Disposition: mitigate (implementation required) · accept (documented risk) · transfer (third-party)*

---

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---------|------------|-----------|-------------|------|
| AR-01 | T-07-03 | Google Fonts host already trusted for the previous font; stylesheet only, no script; system-ui fallback | 07-01 plan threat model | 2026-12-03 |
| AR-02 | T-07-06 | Logout behavior unchanged (no new confirmation, deferred); separated by divider and loss color | 07-02 plan threat model | 2026-12-03 |
| AR-03 | T-07-23 | Disconnect behavior unchanged; confirmation is a deferred idea; danger style distinguishes it | 07-10 plan threat model | 2026-12-03 |
| AR-04 | T-07-30 | Attributes expose only ticker symbols already visible as toggle chips | 07-13 plan threat model | 2026-12-07 |
| AR-05 | T-07-34 | Arial ships with Windows/macOS; no new font names probed beyond Arial | 07-15 plan threat model | 2026-12-07 |
| AR-06 | T-07-35 | Host, URL and `display=swap` link unchanged (index.html untouched) | 07-15 plan threat model | 2026-12-07 |

*Accepted risks do not resurface in future audit runs.*

---

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|------------|---------------|--------|------|--------|
| 2026-12-07 | 38 | 38 | 0 | secure-phase orchestrator (L1 grep depth; auditor skipped per short-circuit rule) |

## Security Audit 2026-12-07
| Metric | Count |
|--------|-------|
| Threats found | 38 |
| Closed | 38 |
| Open | 0 |

---

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
- [x] `status: verified` set in frontmatter

**Approval:** verified 2026-12-07
