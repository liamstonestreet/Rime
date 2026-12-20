# Colors

Open **Appearance → Theme colors**. Rime requests up to eight representative wallpaper swatches and generates seventeen wallpaper-theme colors. The swatch count can be smaller for simple images. Fixed status/fallback colors are separate.

The top swatches show the extracted image colors and sampled coverage in their tooltips. Click one to make it the primary accent. The theme-color strip shows the generated roles; click any chip to edit it. Basic mode names Background, Surface, Primary accent, Secondary accent, Text, and Border. Enable Advanced to select every generated variable individually.

Edit HEX (`#RRGGBB`), RGB channels (0–255), or Hue/Saturation/Lightness sliders. HEX/RGB edits commit on Enter or leaving the field. Primary, secondary, background and text edits in basic mode derive their related shades; Advanced edits affect only the selected variable. Reset color restores the selected role/family. A text/background contrast reading reports low contrast without blocking deliberate choices.

## Modes and saving

- **Wallpaper:** automatic colors, following wallpaper changes.
- **Wallpaper + adjustments:** overrides remembered by wallpaper path. Another wallpaper gets its own adjustments. Moving or renaming a wallpaper gives it a new identity.
- **Custom:** keeps the chosen palette across wallpapers. Entering Custom initially captures the current effective palette.

Edits preview through the same shared theme coordinator as wallpaper changes. Apply saves settings; Cancel restores saved colors. Leaving or hiding the editor discards unapplied edits. Settings previews are separate from persisted settings, so unrelated configuration changes cannot silently save a draft. Generated palette/transition files still update for interprocess preview; these are not the saved override settings.

Palette extraction is cached separately from overrides. Slider previews are debounced and do not launch Discord sync or reload GlazeWM configuration. Apply recommits the palette for native-border persistence and integrations. Saved overrides live in the existing local `bar-appearance.json`; they are not bundled into someone else's fresh installation.

## Discord (optional)

Open **Appearance > App windows & themes > Discord** and check **Enable Discord Material integration (optional)**, select **Primary**, **Secondary**, or **Custom / wallpaper swatch**, and press **Apply Discord settings**. The custom field accepts a swatch's HEX value; selecting a wallpaper swatch as the primary also lets Discord follow that selection.

Sync defaults to off. It only targets an existing Material Discord theme (such as `Material-Discord.theme.css`) in the Equicord, Vencord, Vesktop or Equibop themes folder. It does not install Equicord, download Material, enable a theme, or alter other Discord clients/themes. Missing themes are skipped. The status explains whether sync is off or the target exists. Accent sync changes Material's HSL variables. In the same Discord section, **Background material** also offers Frosted glass and Liquid glass, with staged tint, blur and grain controls. Choose Material to restore its normal background. [Script details and diagnostics](../integrations/discord/README.md).

The automatic primary may differ from the wallpaper's largest region because vividness contributes to its score. Choosing Secondary or an extracted swatch gives explicit control rather than assuming every green wallpaper should generate the same green accent.

## Verification

The native suite covers draft deep copies, override isolation, family derivation, invalid colors, custom persistence, HSL conversion, contrast, and coordinated preview/cancel/apply with fake settings and host adapters. The Discord script has separate fixture tests. Preview rendering verifies the current editor controls and templates; live multi-app recoloring and Equicord reload still need verification after installation.

The color wheel beside HEX/RGB edits hue and saturation for the selected role. Click or drag, or focus it and use Left/Right for hue and Up/Down for saturation. The Lightness slider controls brightness independently. The marker follows changes from HEX, RGB, sliders, and role selection. Edits use the existing preview / Apply / Cancel flow.

App tint exclusions live in **Configure → Exclusions → App integration exclusions**. They only exclude named executables from the optional Windhawk wallpaper-tint effect; they do not alter tiling or workspace placement. Spotlight's /openall app list lives in **Configure > Spotlight > Launch group (/openall)**.
