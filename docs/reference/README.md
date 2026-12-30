Rebuild (needs python3 with pypdf, node, google-chrome):
  python3 check.py nina-3.2-settings.txt plugin-0.8.2-parts.txt plugin-0.10-live.d.ts /tmp/ex.json ../../plugin/Access.cs     entries against NINA's released settings and the plugin's additions
  node check.mjs /tmp/ex.json ../../plugin/prelude.js     runs the examples
  python3 build.py ../nina-javascript-reference.pdf /tmp sequencer-names.json
  python3 check_pdf.py ../nina-javascript-reference.pdf     links, targets, text
Edit entries.py for content and build.py for the Basics chapter. nina-3.2-settings.txt was read from NINA.Sequencer.dll 3.2.0.9001 (NuGet).
plugin-0.8.2-parts.txt has what Catalog.Offered gives for the instructions made of others, read from the plugin with NINA's real elements (as TYPES does in test/Program.cs), plus Switch. Read it again when Catalog.cs changes.
plugin-0.10-live.d.ts has the live values, as Live.Types writes them for the editor. Make it again when Live.cs or NINA changes.
