#!/usr/bin/env bash
# يبني نسخة المتصفح: سكربتات اللعبة نفسها إلى WebAssembly + three.js. الناتج في WebPlayer/dist
set -euo pipefail
cd "$(dirname "$0")/../WebPlayer"
three=0.170.0
if [ ! -f vendor/three.module.min.js ]; then
  mkdir -p vendor
  (cd vendor && npm pack "three@$three" --silent >/dev/null && tar xzf "three-$three.tgz" package/build/three.module.min.js package/LICENSE \
    && mv package/build/three.module.min.js . && mv package/LICENSE three-LICENSE.txt && rm -rf package "three-$three.tgz")
fi
dotnet publish -c Release -o obj/publish --nologo -v q
rm -rf dist && cp -r obj/publish/wwwroot dist
find dist -name '*.gz' -o -name '*.br' -o -name '*.pdb' | xargs rm -f
cp vendor/three.module.min.js dist/
mv dist/_framework dist/runtime # بعض المستضيفات تحجز الأسماء البادئة بشرطة سفلية
du -sh dist
