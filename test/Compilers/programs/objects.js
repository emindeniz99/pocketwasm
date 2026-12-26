export function run(){ const a=[]; for(let i=0;i<100000;i++) a.push({id:i,hp:100+i%7,name:"e"+(i%10)}); let s=0; for(const e of a){ if(e.name==="e3") s+=e.hp; else e.hp-=1 } return s+a[5].hp }
