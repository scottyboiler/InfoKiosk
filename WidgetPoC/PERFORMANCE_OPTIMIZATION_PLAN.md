# Performance Optimization Plan

## Goal
Improve runtime responsiveness and reduce unnecessary CPU/network/UI churn without changing application behavior.

---

## Stage 0 — Baseline and Safety Checks
### Summary
Establish a measurable baseline before making changes so improvements can be validated and regressions are detectable.

### Implementation Summary
- Add lightweight timing around key operations:
  - `RefreshContent()` total duration
  - RSS feed load duration
  - Sports score load duration
  - Weather background update duration
- Record startup timing and perceived UI responsiveness checkpoints.
- Keep instrumentation small and removable.

---

## Stage 1 — Low-Risk, High-Impact Quick Wins
### Summary
Address the highest-value issues with minimal code risk: refresh overlap, unnecessary sequential waits, and repeated linear lookups.

### Implementation Summary
- Add a single-flight guard to prevent overlapping `RefreshContent()` executions.
- Run independent feed display operations in parallel (`Task.WhenAll`) instead of sequential awaits.
- Convert favorite-team lookup lists to `HashSet<string>` per refresh for O(1) membership checks.
- Reduce hot-path debug logging in image decode loops to avoid runtime noise and overhead.

---

## Stage 2 — Network/UI Pipeline Improvements
### Summary
Reduce UI-thread blocking and unnecessary expensive web content reloads while preserving existing functionality.

### Implementation Summary
- Move RSS retrieval/parsing off the UI thread using async network fetch and background parsing.
- Add timeout/cancellation patterns for network-bound refresh operations.
- Avoid unconditional `HtmlContentWebView` reloads; reload only on content changes or on a slower cadence.

---

## Stage 3 — Rendering and Memory Efficiency
### Summary
Eliminate repeated image decode work and lower allocation pressure during ticker/favorites rendering.

### Implementation Summary
- Add in-memory bitmap cache keyed by `(imageUrl, decodeSize)`.
- Reuse decoded logos across ticker and favorites rendering paths.
- Add eviction strategy (size/time based) if memory growth is observed.

---

## Stage 4 — Structural UI Efficiency (Largest Refactor)
### Summary
Replace manual item mutation patterns with collection binding to reduce UI churn and simplify update logic.

### Implementation Summary
- Transition from repeated `Items.Clear()`/`Items.Add()` to `ObservableCollection<T>` + `ItemsSource`.
- Update changed items rather than rebuilding all items where feasible.
- Verify rendering, interaction behavior, and style parity after refactor.

---

## Execution Order Recommendation
1. Complete Stage 1 and validate gains.
2. Implement Stage 2 and re-measure.
3. Implement Stage 3 if rendering/memory overhead remains meaningful.
4. Perform Stage 4 only if profiling still identifies UI churn as a bottleneck.

---

## Validation Checklist Per Stage
- Build passes.
- No behavior changes in user-visible features.
- Measured improvement against Stage 0 baseline.
- No regressions in refresh reliability, UI responsiveness, or memory footprint.
