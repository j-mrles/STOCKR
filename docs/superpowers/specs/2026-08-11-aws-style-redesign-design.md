# STOCKR AWS-Style Frontend Redesign

## Overview

Full visual overhaul of all 9 STOCKR frontend pages, adopting AWS.com's design patterns with a custom blue-to-green gradient accent. Token-first approach with light/dark mode toggle.

## Design Decisions

- **Approach**: Token-first refactor — define all tokens as CSS custom properties, then update every component
- **Color scheme**: AWS-style light mode default + dark mode toggle
- **Accent**: Animated blue-to-green gradient (`#0ea5e9` → `#059669`), never flat — always transitioning via CSS animation
- **Typography**: Inter only, drop all monospace (Geist Mono)
- **Layout**: AWS structural patterns — generous whitespace, card components, full-bleed hero, multi-column footer
- **Imagery**: Professional stock/finance photography from Unsplash throughout landing page
- **Branding**: "Built by GalaxyLabs" with link to galaxylabs.net
- **No emojis** anywhere in the UI

## Theme Tokens

### Light Mode (default)
```scss
--bg: #ffffff;
--bg-alt: #f2f3f3;
--surface: #ffffff;
--text-primary: #16191f;
--text-secondary: #545b64;
--border: #d5dbdb;
--nav-bg: #232f3e;
--nav-bg-top: #1a1a2e;
--card-shadow: 0 1px 2px rgba(0,0,0,0.08);
--card-shadow-hover: 0 4px 16px rgba(0,0,0,0.12);
--gradient: linear-gradient(135deg, #0ea5e9, #059669);
--accent: #0ea5e9;
--accent-green: #059669;
--success: #1a8a42;
--error: #d13212;
--table-header-bg: #f2f3f3;
--hover-bg: #f2f3f3;
```

### Dark Mode
```scss
--bg: #0a0a0a;
--bg-alt: #111111;
--surface: #161616;
--text-primary: #f2f3f3;
--text-secondary: #aab7b8;
--border: rgba(255,255,255,0.12);
--nav-bg: #000000;
--nav-bg-top: #050510;
--card-shadow: 0 1px 2px rgba(0,0,0,0.3);
--card-shadow-hover: 0 4px 16px rgba(0,0,0,0.5);
--success: #62c073;
--error: #e5534b;
--table-header-bg: #1a1a1a;
--hover-bg: rgba(255,255,255,0.04);
```

### Animated Gradient
All gradient elements use `background-size: 200% 100%` with this keyframe:
```css
@keyframes gradientFlow {
  0% { background-position: 0% 50%; }
  50% { background-position: 100% 50%; }
  100% { background-position: 0% 50%; }
}
```
Applied to: CTAs, nav active indicator, footer top border, metric numbers (text gradient), score bar fills, section labels, chip dot glow.

## Typography Scale (Inter only)
- Display: 52px/700, -1px tracking
- H1: 32px/700
- H2: 24px/600
- H3: 18px/600
- Body: 16px/400
- Small: 14px/400
- Caption: 12px/500, uppercase, letter-spacing 2px

## App Shell

### Utility Bar
- 32px thin bar above nav
- Dark background (`--nav-bg-top`)
- Left: "Powering real-time sentiment intelligence"
- Right: "Built by GalaxyLabs" (linked)

### Navigation Bar
- Full-width, `--nav-bg` (#232f3e light / #000 dark), 56px height, sticky
- Logo: "STOCKR" 18px/700 white, left-aligned
- Links: Home, Analytics, News, Trading, Portfolio, Settings, Learn
- Active link: white text + animated gradient bottom border (2px)
- Right: search input (dark inset, 200px), sun/moon theme toggle, Logout ghost button
- Mobile: hamburger → slide-out drawer

### Theme Toggle
- Sun/moon icon button in nav bar
- Toggles `data-theme` attribute on `<html>`
- Persists preference (localStorage)

### Footer
- Dark background (#232f3e)
- Animated gradient top border (2px)
- 4-column grid: STOCKR, Features, Resources, Legal
- Bottom bar: "Built by GalaxyLabs" + copyright

## Pages

### Landing Page
1. **Hero**: Full-bleed dark gradient background, left text (chip + headline + sub + 2 CTAs), right side professional trading image with rounded corners and shadow. Radial blue-green glow behind image.
2. **How It Works**: 3-column card grid with SVG gradient icons, descriptions, and photography per card. Cards lift on hover.
3. **Showcase**: Side-by-side image + text section (AWS pattern). Candlestick chart image left, text + CTA right.
4. **Metrics Strip**: 4-column stats with animated gradient text numbers.
5. **CTA Section**: Dark background, centered headline + gradient CTA, subtle background image overlay.

### Dashboard (Home)
- Page header with title + gradient CTA button
- 3 account metric cards (Portfolio Value, Buying Power, Today's Change)
- Watchlist table in card container: gray header row, clean data rows, sentiment chips, animated gradient score bars

### Portfolio
- Same card/table patterns as dashboard
- Connect Robinhood banner with gradient CTA
- Holdings table with sortable columns
- Green/red P&L coloring

### Analytics, News, Trading, Settings, Learn
- Consistent page header pattern
- Content in card containers with border, rounded 12px, shadow
- Forms: rounded 8px inputs, gradient border on focus
- Primary buttons: animated gradient everywhere
- Tables: same gray header + clean row pattern

## Files to Modify

1. `frontend/src/styles.scss` — Global tokens, theme system, base styles
2. `frontend/src/index.html` — Remove Geist Mono font, add theme script
3. `frontend/src/app/app.component.html` — New nav structure with utility bar, theme toggle, footer
4. `frontend/src/app/app.component.scss` — Complete nav/footer restyling
5. `frontend/src/app/app.component.ts` — Theme toggle logic
6. `frontend/src/app/pages/landing/*` — Full landing page redesign
7. `frontend/src/app/pages/home/*` — Dashboard restyling
8. `frontend/src/app/pages/portfolio/*` — Portfolio restyling
9. `frontend/src/app/pages/analytics/*` — Analytics restyling
10. `frontend/src/app/pages/news/*` — News restyling
11. `frontend/src/app/pages/trading/*` — Trading restyling
12. `frontend/src/app/pages/settings/*` — Settings restyling
13. `frontend/src/app/pages/learn/*` — Learn restyling
14. `frontend/src/app/pages/login/*` — Login restyling

## Reference
Visual mockup: `frontend/src/assets/mockup.html`
