Rebuild (needs python3 with pypdf, node, google-chrome):
  python3 check.py nina-3.2-settings.txt /tmp/ex.json     entries against NINA's released settings
  node check.mjs /tmp/ex.json ../../plugin/prelude.js     runs the examples
  python3 build.py ../nina-javascript-reference.pdf /tmp sequencer-names.json
  python3 check_pdf.py ../nina-javascript-reference.pdf     links, targets, text
Edit entries.py for content and build.py for the Basics chapter. nina-3.2-settings.txt was read from NINA.Sequencer.dll 3.2.0.9001 (NuGet).
