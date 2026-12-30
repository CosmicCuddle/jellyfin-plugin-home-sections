# CosmicFin Home Sections catalogue

Catalogue URL: https://raw.githubusercontent.com/CosmicCuddle/jellyfin-plugin-home-sections/main/manifest.json

This public GPL-3.0 fork retains the upstream Home Screen Sections plugin GUID, runtime name, assembly name and configuration namespace for an in-place upgrade. It must never run alongside the upstream plugin. The catalogue starts empty.

## Release procedure
1. Commit the new four-part version to Properties/AssemblyInfo.cs; confirm target Jellyfin 12.4.0 and run development CI.
2. Test the exact candidate on an isolated instance, including permissions, existing settings, homepage navigation, pagination and rollback.
3. From Actions > CosmicFin catalogue release > Run workflow (main), supply the exact tested source SHA, version and release notes. Leave Publish unticked for package-only verification. Tick Publish only after owner approval of the tested source. The workflow builds/tests, checks actual assembly version, packages DLL, licence and logo, attaches corresponding GPL source and SHA256 checksums, and publishes the catalogue only after release assets exist.
4. Never reuse a released version. If a publication succeeds but the manifest push fails, reconcile the already-published tag and actual checksum before editing the manifest; do not overwrite release assets.

## Migration
Before switching, confirm installed Jellyfin version, current plugin version and actual settings backup. Verify catalogue install and rollback on staging. Keep File Transformation and Plugin Pages compatible. The upstream catalogue also carries other plugins; do not blindly remove it. The shared GUID means upstream versions can compete with the fork. Verify per-plugin automatic update controls on the actual server and disable automatic HSS updates until repository source precedence is verified or a filtered upstream catalogue is designed. Retain dependencies and existing configuration. Select the CosmicCuddle package explicitly. Do not uninstall or reset the existing plugin without a tested migration plan.

No candidate has been approved for publication yet. No NAS changes performed.
