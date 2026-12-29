#!/bin/bash
# Compiles out/PanelPK.exe away from Windows, with the compiler of Microsoft (dotnet-sdk) and the libraries of .NET Framework
# 4.7.2 itself: another library would let through what a real Windows does not have. On Windows there is build.cmd.
#   tools/build.sh [folder with the reference assemblies]
set -e
cd "$(dirname "$0")/.."
net=${1:-../dash/net472}
csc=$(ls -d /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | tail -1)
mkdir -p out
# the list is written for the compiler of Windows
tr -d '\r' < build.rsp | tr '\\' / | sed "s#^-reference:System#-reference:$net/System#" > /tmp/cockpit.rsp
dotnet "$csc" -nologo -noconfig -nostdlib+ -deterministic+ -langversion:5 -warnaserror+ -nowarn:1701,1702 -reference:"$net/mscorlib.dll" @/tmp/cockpit.rsp
python3 tools/check_api.py out/PanelPK.exe "$net" lib
