# Self-hosted front-end libraries

Served from our own origin instead of Google Fonts or a CDN, so no visitor IP address is sent to a
third party without consent (GDPR, see LG München, 20.01.2022, 3 O 17493/20). Keep the license files.

| Folder         | What                                         | Source                                                                 | License |
|----------------|----------------------------------------------|------------------------------------------------------------------------|---------|
| `fonts/`       | Cormorant Garamond + Inter, 400/500/600, woff2 | `fonts.googleapis.com/css2` (URLs rewritten to the local files in `fonts.css`) | SIL OFL 1.1 (`OFL-*.txt`) |
| `bulma/`       | Bulma 1.0.4 (`css/bulma.min.css`)             | npm `bulma@1.0.4`                                                      | MIT (`LICENSE`) |
| `fontawesome/` | Font Awesome Free 6.5.2 (`css/all.min.css`, `webfonts/`) | npm `@fortawesome/fontawesome-free@6.5.2`                     | Icons CC BY 4.0, fonts OFL 1.1, code MIT (`LICENSE.txt`) |

To update one, download the new version from the same source, replace the files and update this table.
