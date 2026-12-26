export function run(){ let n=0; for(let i=0;i<20000;i++){ const s=("player "+i+" has "+(i*7)+" coins").toUpperCase().split(" "); n+=s[1].length+s.indexOf("HAS")+s.join("-").length } return n }
