game="gold :i\nset-gold i:\nplayer :i\nhidden :i\nset-hidden i:\nsay ii:\necho iii:\nsum ii:i\ncount ii:i\ndeep ii:i\nbest iiiiiiiii:\nnext i:i\nblob iii:\nmake :i\nuse i:i\nmaybe iii:\nask ii:i\nrisky ii:"
hero="name ii:\nset-name iii:\nhp i:i\nset-hp ii:\nheal ii:"
secret="key ii:"
shop="greet ii:i\nprices i:i\npick ii:i\nnames :i\nrare i:i\nraw :i\nopt :i\ntry i:i"
out=['(module']
names=[]
def sig(s):
    p,r=s.split(':'); return ''.join(' (param i32)' for _ in p)+(' (result i32)' if r else ''), len(p)
def imp(pre,lst):
    for l in lst.split('\n'):
        n,s=l.split(' '); t,k=sig(s); idn='$i%d'%len(names)
        out.append('  (import "guest:game/game" "%s%s" (func %s%s))'%(pre,n,idn,t)); names.append((pre+n,t,k,idn))
imp('',game); imp('[method]hero.',hero); imp('[method]secret.',secret)
for ty in ('hero','secret'):
    idn='$i%d'%len(names); out.append('  (import "guest:game/game" "[resource-drop]%s" (func %s (param i32)))'%(ty,idn)); names.append(('drop-'+ty,' (param i32)',1,idn))
out.append('  (memory (export "memory") 2 64)')
out.append('  (global $r (mut i32) (i32.const 1024)) (global $mode (mut i32) (i32.const 0)) (global $ret (mut i32) (i32.const 0)) (global $n (mut i32) (i32.const 0))')
out.append('  (func (export "set") (param i32 i32 i32) (global.set $r (local.get 0)) (global.set $mode (local.get 1)) (global.set $ret (local.get 2)))')
out.append('''  (func (export "cabi_realloc") (param i32 i32 i32 i32) (result i32)
    (global.set $n (i32.add (global.get $n) (i32.const 1)))
    (if (i32.eq (global.get $mode) (i32.const 1)) (then (global.set $r (i32.add (global.get $r) (local.get 3))) (return (i32.sub (global.get $r) (local.get 3)))))
    (if (i32.eq (global.get $mode) (i32.const 2)) (then unreachable))
    (if (i32.eq (global.get $mode) (i32.const 3)) (then (drop (call $i0))))
    (if (i32.eq (global.get $mode) (i32.const 4)) (then (drop (memory.grow (i32.const 1)))))
    (if (i32.eq (global.get $mode) (i32.const 5)) (then (call $i%d (global.get $ret))))
    (if (i32.eq (global.get $mode) (i32.const 6)) (then (return (i32.load (i32.add (i32.const 65536) (i32.shl (i32.and (global.get $n) (i32.const 63)) (i32.const 2)))))))
    (global.get $r))''' % (len(names)-2))
for i,(n,t,k,idn) in enumerate(names):
    out.append('  (func (export "i_%d")%s (call %s%s))'%(i,t,idn,''.join(' (local.get %d)'%j for j in range(k))))
for l in shop.split('\n'):
    n,s=l.split(' '); p,r=s.split(':')
    out.append('  (func (export "guest:shop/shop#%s")%s (result i32) (global.get $ret))'%(n,''.join(' (param i32)' for _ in p)))
out.append(')')
open('plug.wat','w').write('\n'.join(out))
print('\n'.join('%d %s %d'%(i,n,k) for i,(n,t,k,idn) in enumerate(names)))
