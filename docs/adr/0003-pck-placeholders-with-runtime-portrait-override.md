# Bundle Placeholder Art in `.pck` with a Runtime Custom Portrait Override Folder

Status: accepted

We will keep all real classmate photographs and personal memes out of Git: the repository and shipped `.pck` will contain clean **Placeholder Art**, while the installed mod exposes an external **Custom Portrait Override** folder where players can drop images named after cards or the character to replace portraits at runtime.

## Considered Options

- **Commit classmate photos directly into Git and `.pck`**: Simplest build pipeline, but risks leaking personal photos on a public repository and prevents other players from swapping in their own friends' portraits.
- **Build-time-only local override**: Protects Git privacy, but forces anyone who wants to insert classmate portraits or memes to install Godot and rebuild the `.pck`.
- **`.pck` placeholders + runtime external override folder**: Keeps Git clean and privacy-safe, guarantees out-of-the-box visual completeness via `.pck`, and lets any end user drop classmate photos or memes into the mod folder with zero build tooling.

## Consequences

- Refines ADR-0001: `.pck` remains the authoritative bundle for scenes, localization, and default placeholder art, while a narrow, cached runtime override loader handles optional user-provided images.
- The runtime override loader must normalize arbitrary aspect ratios (center-crop/scale) and cache textures once so uneven photos never distort card frames or leak GPU memory.
- Ships a clear folder guide mapping card/character IDs to filenames so non-technical friends can drop images in effortlessly.
