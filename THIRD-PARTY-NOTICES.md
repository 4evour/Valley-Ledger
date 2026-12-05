# Third-party notices

## Original code

Valley Ledger original source is licensed under the repository's MIT LICENSE. This does not license game content or third-party encyclopedia material.

## Local runtime dependencies (not redistributed)

Stardew Valley, StardewModdingAPI/SMAPI, MonoGame, xTile and Harmony (already supplied by the installed SMAPI) are referenced from the user's local installation. This repository and its technical test ZIP do not contain their assemblies, textures or decompiled source. Users must obtain the game and SMAPI separately under their applicable terms.

Chests Anywhere and Lookup Anything were consulted as references; they are not required installs, and this technical package does not include their source or binaries.

## Encyclopedia source review

On 2026-12-05, the English Stardew Valley Wiki copyright page (revision 139502) identifies its general content license as CC BY-NC-SA 3.0 Unported. See:

- https://stardewvalleywiki.com/Stardew_Valley_Wiki:Copyrights
- https://stardewvalleywiki.com/mediawiki/index.php?title=Stardew_Valley_Wiki:Copyrights&oldid=139502
- https://creativecommons.org/licenses/by-nc-sa/3.0/

This is **not** a claim that every file, image, game asset or external wiki is covered. Page-specific exceptions and provenance must be checked. Derived English Wiki datasets would need attribution, source revisions, a change notice and the applicable noncommercial/share-alike license separate from MIT code. The historical alpha.4 package contains no Wiki dataset. The alpha.5 Chinese-text dataset has a separately reviewed, text-specific license described below; game images remain excluded.

BWIKI research caches are a separate source with unresolved redistribution terms; the English Wiki license must not be applied to those caches. They remain excluded from source control and packages.


## Bundled official Chinese Wiki text (alpha.5)

`assets/knowledge/ledger.json` includes factual article text and tables adapted from the **Stardew Valley official Chinese Wiki contributors**, supplied by the public `cristinakity/offline-stardew-valley-wiki` v2.0.0 snapshot (`20260811T015121Z-7206e5e0cacc`).

These derived texts are **CC BY-SA 3.0**, based on the Chinese pages’ explicit text-specific copyright footer. They are not MIT. The snapshot repository's generic NC-SA notice/icon differs from that explicit text grant; the review records this distinction and applies only to the text. Each accepted page preserves the original notice, revision link, author-history link and rendered checksum. Original game images, flavor-description columns, scripts and raw HTML are excluded.

See `KNOWLEDGE-LICENSE.md` (in packages) / `docs/KNOWLEDGE-LICENSE.md` (in source) for attribution, license links and modifications. Review evidence: `docs/evidence/official-zh-text-review.json`. Coverage: `docs/evidence/knowledge-coverage.json`. Missing fields do not mean no uses; this is not a claim of complete encyclopedic coverage.
