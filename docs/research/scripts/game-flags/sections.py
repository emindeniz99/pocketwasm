"""sections.py APK LIBRARY READELF: the size of both, and of the sections of the library"""
import sys,os,re,subprocess,gzip
f,s,r=sys.argv[1:]; t=subprocess.run([r,"-SW",s],capture_output=True,text=True).stdout; S={m[1]:(int(m[2],16),int(m[3],16)) for m in re.finditer(r"\]\s+(\.\S+)\s+\S+\s+\w+\s+(\w+)\s+(\w+)",t)}; b=open(s,"rb").read(); g=lambda n:S.get(n,(0,0))[1]//1000
a=S.get(".rela.dyn",(0,0))[0]; print("|",os.path.basename(f)[:-4],"|",os.path.getsize(f)//1000,"|",len(b)//1000,"|",len(gzip.compress(b,9))//1000,"|",g(".text"),"|",g(".eh_frame"),"|",g(".eh_frame_hdr"),"|",g(".gcc_except_table"),"|",g(".rela.dyn"),"|",repr(b[a:a+4]) if a else "","|",g(".relr.dyn"),"|")
