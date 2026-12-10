# WellStrap website

The public landing page for WellStrap: a single static page with no build step.

## What is here

| Path | Contents |
|---|---|
| `index.html` | The page. Layout and colors are written inline on each element. |
| `css/styles.css` | Page basics: background, link colors, focus outline. |
| `images/` | Photos, app screen mockups (`screen-*.jpg`), the logo and the favicon. |
| `robots.txt`, `sitemap.xml` | Search engine crawl files. |
| `images/og-image.jpg` | The 1200×630 picture shown when the page is shared. |
| `images/CREDITS.md` | Where each photo came from and its license status. |

## View it locally

From this folder:

```bash
python -m http.server 8080
```

Then open `http://localhost:8080`.

## Publish it

Upload the folder as it is to any static host (GitHub Pages, Cloudflare Pages, Netlify, or a folder on a web server). Nothing needs compiling.

## Before going live

- **Photo licenses.** Read `images/CREDITS.md`. Most of the photos are Unsplash+ files, which need an active Unsplash+ subscription, and this repository is public.
- **Address.** The canonical URL, Open Graph and X tags, structured data, `robots.txt` and `sitemap.xml` all assume the site is served at `https://wellheaddynamics.com/`. If the address differs (for example `www.` or a subfolder), search and replace that URL in `index.html`, `robots.txt` and `sitemap.xml`.
- **Fonts.** Barlow Condensed and Inter load from Google Fonts.
- **App screens.** The `screen-*.jpg` images are crops of the mockups in `docs/mockups`, with fictional demo data. Replace them with real screenshots when the app is ready to show.
- **Contact.** Licensing enquiries go to sales@wellheaddynamics.com, matching `COMMERCIAL.md`.
