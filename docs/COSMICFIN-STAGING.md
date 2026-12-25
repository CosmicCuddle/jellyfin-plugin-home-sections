# CosmicFin Home Sections — development test candidate

GPL-3.0 fork of IAmParadox27/jellyfin-plugin-home-sections, based on upstream 3.0.4.0. Assembly 3.0.4.3-cosmicfin-dev.1 targets Jellyfin 12.4.0. Not a catalogue release or production installation package. Retains upstream plugin ID, assembly name and configuration namespace deliberately; never load both copies simultaneously. The archive contains the candidate DLL, licence, corresponding source, build information and hashes, not a full dependency bundle. Confirm dependency compatibility and actual assembly metadata in staging before considering replacement. No automatic deployment.

## Test gates

Use an isolated Jellyfin 12.4.0 instance with synthetic media and separate config/data, matching compatible File Transformation and Plugin Pages versions. Do not mount production configuration, databases or media writable. Do not copy account credentials or watch-history exports to GitHub. Record original plugin version, file list, hashes and configuration backup offline. Verify startup, transform registration, user settings and correct displayed candidate version. Test admin and restricted accounts; verify allowed libraries only and no unintended playback history changes.

Compare upstream and fork on the same fixture, with grouping off/on, identical enabled sections and no active scan. Five cold and five warm samples per variant; record time to first usable row, last section completion, per-section median/max, server response time, CPU and errors. Use network Timing only, redact IDs/tokens. Include bulk additions to one series, multiple seasons, mixed libraries, empty libraries, watched filters, missing parents, navigation away and back, pagination/scroll, mobile and TV remote focus, save/reload and account changes. Check no duplicate DLL, stale user results or blocked navigation. Four-request limit is experimental; total load time may increase. Do not claim improvement based on compile or model tests alone.

## Rollback gate

Before any approved live installation, confirm installation type and plugin/config paths and perform offline backup while server is stopped; preserve full upstream plugin directory and settings, user preferences and separate plugin settings. Keep upstream 3.0.4.0 rollback package locally. Verify original plugin metadata and catalogue auto-update behavior. Stage and rehearse exact replacement and rollback; do not uninstall the upstream plugin or clear configuration merely to install the fork. Never overwrite or modify watch-history database to test this plugin. Restore original files/config offline and restart if startup, access or performance regressions occur. Live installation needs separate owner approval and environment-specific instructions.

Caching deferred until measured need. The prior candidate introduced no cache.

## 3.0.4.2 candidate

HSS10 retains an initial 16-item read and prefetches 64 at a time thereafter, evaluating each original 16-item grouping checkpoint. Stable ordered-input models must match prior results. Verify actual Jellyfin query ordering, especially tied DateCreated, concurrent library updates, permissions, and grouped card equivalence. Larger reads may fetch up to 48 extra items when a checkpoint completes early; actual database performance remains unverified. Keep the previous 3.0.4.1 candidate for rollback as well as upstream. No cache is added.

## 3.0.4.3 experimental cache

Opt-in section checkbox, initially off. Only administrator accounts with grouping enabled, Hide Watched off, and matching permitted virtual folder qualify. 60-second absolute TTL, 128 entries, max 16 IDs each; memory only, no DTOs. Re-query current scoped IDs and standalone visibility, reject invalidated generations, clear on library add/update/remove, user update and plugin config save. No stale-while-revalidate or background work. Empty results and other users use fresh queries. Test actual event coverage, authorization, cache hit/miss timing, add/remove/change visibility, current playback badges, settings toggles and rollback before broader rollout. Event API compatibility and cache integration not yet verified; standalone cache checks run in CI. Keep v3.0.4.2 for rollback.
