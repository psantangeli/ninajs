#!/bin/sh
# Builds everything and makes out/ninajs.zip: plugins/, install.cmd and the examples.
set -e
cd "$(dirname "$0")"
(cd editor && npm ci && node build.mjs)
dotnet build neighbor && dotnet build plugin
rm -rf out && mkdir -p out/pkg/plugins/NinaJs out/pkg/plugins/NinaJsNeighbor
b=plugin/bin/Debug/net8.0-windows
cp $b/NinaJs.dll $b/NinaJs.pdb $b/ClearScript*.dll $b/demo.js out/pkg/plugins/NinaJs/
find $b/runtimes/win-x64 -name 'ClearScriptV8.win-x64.dll' -exec cp {} out/pkg/plugins/NinaJs/ \; 2>/dev/null || true
cp -r plugin/editor out/pkg/plugins/NinaJs/
cp neighbor/bin/Debug/net8.0-windows/NinaJsNeighbor.dll out/pkg/plugins/NinaJsNeighbor/
cp package/*.cmd examples/*.js out/pkg/
test -f out/pkg/plugins/NinaJs/ClearScriptV8.win-x64.dll || { echo "ClearScriptV8.win-x64.dll is missing"; exit 1; }
(cd out/pkg && zip -qr ../ninajs.zip .)
echo out/ninajs.zip
