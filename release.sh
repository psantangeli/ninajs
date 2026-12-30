#!/bin/sh
# Builds the plugin and makes out/JavaScript.zip for users. NINA's plugin manager unpacks it into a folder it names itself,
# so the plugin's files are at the top of the zip.
set -e
cd "$(dirname "$0")"
(cd editor && npm ci && node build.mjs)
dotnet build plugin -c Release
b=plugin/bin/Release/net8.0-windows; o=out/JavaScript; n=${NUGET_PACKAGES:-$HOME/.nuget/packages}; m=editor/node_modules
rm -rf $o out/JavaScript.zip && mkdir -p $o/licenses $o/examples
cp $b/NinaJs.dll $b/NinaJs.pdb $b/demo.js $b/ClearScript*.dll $o/
cp "$(find $b -name ClearScriptV8.win-x64.dll | head -1)" $o/
cp -r plugin/editor $o/
cp examples/*.js $o/examples/
cp LICENSE $o/LICENSE.txt; cp package/README.txt docs/nina-javascript-reference.pdf $o/
v=$(sed -n 's/.*Include="Microsoft.ClearScript.V8" Version="\([^"]*\)".*/\1/p' plugin/NinaJs.csproj)
c=$n/microsoft.clearscript.v8.native.win-x64/$v
cp $c/License.txt $o/licenses/ClearScript-and-V8.txt
for f in LICENSE LICENSE.v8 LICENSE.fdlibm LICENSE.strongtalk; do cp $c/licenses/V8/$f $o/licenses/V8-$f.txt; done
cp $m/monaco-editor/LICENSE $o/licenses/monaco-editor.txt
cp $m/monaco-editor/ThirdPartyNotices.txt $o/licenses/monaco-editor-ThirdPartyNotices.txt
cp $m/dompurify/LICENSE $o/licenses/DOMPurify.txt; cp $m/marked/LICENSE.md $o/licenses/marked.txt
cp plugin/acorn-LICENSE.txt $o/licenses/acorn.txt
for f in NinaJs.dll ClearScriptV8.win-x64.dll ClearScript.V8.dll ClearScript.Core.dll ClearScript.V8.ICUData.dll editor/editor.js; do test -f $o/$f || { echo "$f is missing"; exit 1; }; done
(cd $o && zip -qr ../JavaScript.zip .)
sha256sum out/JavaScript.zip 2>/dev/null || shasum -a 256 out/JavaScript.zip
