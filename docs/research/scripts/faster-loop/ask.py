"""ask.py PROJECT.pbxproj: the script of the Xcode project asks its own compiler for the option before it gives it to il2cpp"""
import sys,re,os
p=sys.argv[1]; t=open(p).read(); t=re.sub(r' *--compiler-flags=\\"[^"]*\\"(?:\\n)?','',t); a='--configuration=\\"$IL2CPP_CONFIG\\"'; assert t.count(a)==1
o="-tail-dup-pred-size=5000"; t=t.replace(a,a+' --compiler-flags=\\"$(xcrun clang -mllvm '+o+' -x c -c /dev/null -o /dev/null 2>/dev/null && echo -fembed-bitcode=off -mllvm '+o+')\\"'); open(p,"w").write(t)
