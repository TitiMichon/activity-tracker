# Pixel art

The app's hand-drawn art (#164). Drop the PNGs here: Claude copies them where the app uses them.

| Folder | What goes in it |
|---|---|
| [app/](app/) | The app's own look: the logo (launcher icon), the splash |
| [icons/](icons/) | General icons: tabs, buttons, trackers |
| [themes/](themes/) | One folder per theme, e.g. [themes/starry-night/](themes/starry-night/) |

## Rules for every PNG

- **Real size**: 1 art pixel = 1 image pixel, never scaled up. The app shows it ×2 (1 art pixel = 2 dp), without smoothing.
- **Transparent background** where nothing is drawn.
- **No anti-aliasing**: hard edges, no in-between colors.
- **Names**: lowercase with dashes, e.g. `moon.png`, `tab-today.png`.
- Your Pixelorama files (`.pxo`) can sit next to the PNGs, so the originals are kept too.

## Recolored by the theme

To let each theme recolor a drawing, draw it with only these key grays (no other shade of gray):

| Key | Role |
|---|---|
| `#FFFFFF` | highlight |
| `#AAAAAA` | main color |
| `#555555` | shade |
| `#000000` | outline |

Any other color stays as drawn (e.g. a cat's pink nose).
