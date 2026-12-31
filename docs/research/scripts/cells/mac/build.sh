#!/bin/bash
# build.sh NAME PROJECT: the 22 loads with the core of a project, by Unity's compiler, linker, il2cpp and its release settings for macOS on ARM64. out/NAME/app
# Before it, in this folder: Loads.cs is bench/programs/Loads.cs with Loads.diff; out/counted.o and out/Baselib.o come from clang++ -O2, the second with il2cpp's folders external/baselib/Include and Platforms/OSX/Include.
# Nothing that it makes may be published: it holds Unity's code.
set -e; B=$PWD; n=$1; project=$2; S="${SCRIPTING:?the folder Contents/Resources/Scripting of an editor}"; o=$B/out/$n; mkdir -p $o/in
csc(){ local dlls=$1; shift; dotnet $S/DotNetSdkRoslyn/csc.dll -nologo -noconfig -nostdlib -langversion:9.0 -optimize+ -deterministic -warn:0 "-define:UNITY_5_3_OR_NEWER;UNITY_2021_3_OR_NEWER;UNITY_2022_1_OR_NEWER;UNITY_6000_0_OR_NEWER;UNITY_STANDALONE;UNITY_STANDALONE_OSX;ENABLE_IL2CPP;NETSTANDARD;NETSTANDARD2_1" -r:$S/NetStandard/ref/2.1.0/netstandard.dll $(find $S/NetStandard/compat/2.1.0/shims $dlls -name '*.dll' | sed 's/^/-r:/') "$@"; }
mkdir -p $o/dll; csc $o/dll -target:library -define:NONE -out:$o/dll/PocketWasm.dll $(find $project/src/PocketWasm -name '*.cs' -not -path '*/obj/*' -not -path '*/bin/*' | LC_ALL=C sort)
csc $o/dll -target:exe -out:$o/in/app.exe $B/Loads.cs $project/bench/programs/Ours.cs
cp $S/MonoBleedingEdge/lib/mono/unityaot-macos/*.dll $S/MonoBleedingEdge/lib/mono/unityaot-macos/Facades/*.dll $o/dll/PocketWasm.dll $o/in/
echo '<linker><assembly fullname="app" preserve="all"/></linker>' > $o/app.xml; args=(); for d in $o/in/*; do args+=(--allowed-assembly=$d); done
$S/il2cpp/build/deploy/UnityLinker --out=$o/linked --search-directory=$o/in --include-directory=$o/in --dotnetruntime=il2cpp --dotnetprofile=unityaot-macos --use-editor-options --rule-set=Experimental --platform=MacOSX --architecture=ARM64 --include-link-xml=$o/app.xml --include-unity-root-assembly=$o/in/app.exe --include-unity-root-assembly=$o/in/PocketWasm.dll "${args[@]}" > $o/linker.log 2>&1 || { tail -5 $o/linker.log; exit 1; }
$S/il2cpp/build/deploy/il2cpp --convert-to-cpp --directory=$o/linked --generatedcppdir=$o/cpp --data-folder=$o/Data --dotnetprofile=unityaot-macos --platform=MacOSX --architecture=ARM64 --emit-null-checks --enable-array-bounds-check > $o/il2cpp.log 2>&1 || { tail -5 $o/il2cpp.log; exit 1; }
ls $o/cpp | wc -l; echo converted $n
export PATH=/usr/bin:/bin:$PATH; $S/il2cpp/build/deploy/il2cpp --compile-cpp --platform=MacOSX --architecture=ARM64 --configuration=Release --dont-deploy-baselib --generatedcppdir=$o/cpp --outputpath=$o/made/app --cachedirectory=$o/cache --dotnetprofile=unityaot-macos > $o/compile.log 2>&1 || true
grep "error:" $o/compile.log | grep -v baselib.a | head -5; cd $B; python3 relink.py $n out/counted.o out/Baselib.o | head -1; ls -la $o/app
