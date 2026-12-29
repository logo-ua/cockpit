#!/bin/sh
# Packs COCKPIT-Setup.exe out of what has been built, and COCKPIT-Setup.zip with it inside. NSIS 3.09 or later is needed.
set -e
cd "$(dirname "$0")"
makensis -V2 -INPUTCHARSET UTF8 -DAPP=cockpit -DVERSION=2.1.1 -DICON=../src/app.ico -DLIST=files.nsh -DOUT=../COCKPIT-Setup.exe -DWEBVIEW_SETUP=../lib/MicrosoftEdgeWebview2Setup.exe -DCOCKPIT_EXE=../out/PanelPK.exe setup.nsi
cd ..
python3 -c "import zipfile; zipfile.ZipFile('COCKPIT-Setup.zip', 'w', zipfile.ZIP_DEFLATED).write('COCKPIT-Setup.exe')"
ls -l COCKPIT-Setup.exe COCKPIT-Setup.zip
