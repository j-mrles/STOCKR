# Deferred items (phase 07)

- 07-08: `PortfolioComponent.sortedPositions()` subtracts values as numbers, so sorting by Symbol
  (a string) yields NaN and leaves the order unchanged. Pre-existing logic; the plan keeps TS logic
  untouched. The Symbol header is keyboard-operable and announces its sort state, but the order does
  not change. Fix later with a string-aware comparator.
  status: acknowledged
