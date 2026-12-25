# Player illustration metadata

The five columns before entitlement_id are fictional editable suggestions. Use #RRGGBB for skincolor, facial_color and hair_color. A blank facial_color inherits hair_color.

- hair_type accepts Bald, BuzzCut, ShortStraight, ShortCurly, Afro, Medium, Long or ManBun.
- facial_type accepts None, Stubble, Goatee, ShortBeard, FullBeard or Moustache.
- Keep names unique within each role. Custom or ambiguous names retain the original artwork.
- Run PlayerAppearanceTests and compare live and checkpoint catalogue identifiers before and after cosmetic edits.
- Verify DlcContentClassificationTests, EntitlementEngineTests and OnlineDraftCatalogEditorTests for changes to CSV loading.

The current illustration has painted hair and a beard. To add interchangeable styles, start with a clean-shaven head, visible scalp and separate skin shading. Draw the overlays once for each head angle.
