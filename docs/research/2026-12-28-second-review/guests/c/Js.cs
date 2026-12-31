using System; using System.IO; using System.Collections.Generic; using PocketWasm;
static class J {
  public static void Go(Func<Game> mk, Func<Game,ScriptHost> start){
    string[] scripts={
      "var a=[]; for(var i=0;i<200;i++) a=[a]; a",
      "var a={}; for(var i=0;i<200;i++) a={x:a}; a",
      "var a=[]; a.push(a); a",
      "var o={}; o.o=o; o",
      "'x'.repeat(20<<20)",
      "new Uint8Array(20<<20)",
      "var a=new Array(3000000).fill(null); a",
      "var o={}; for(var i=0;i<300000;i++) o['k'+i]=i; o",
      "'\\ud800'", "'a\\udfffb\\ud83d'", "({'\\ud800':1})",
      "-0", "NaN", "2n**64n", "-(2n**63n)", "2n**63n-1n", "Symbol('x')", "(function(){})", "new Map([[1,2]])", "new Proxy({}, {ownKeys(){ throw new Error('keys'); }})",
      "({get x(){ throw new Error('getter'); }})", "({get x(){ return game.make(); }})", "new Proxy([], {get(t,k){ if(k==='length') return 4294967295; return 1; }})",
      "({length: 5})", "Object.create(null)", "new Date(0)", "/re/", "[,,1]", "[undefined, null]", "var a=[1,2,3]; Object.defineProperty(a,1,{get(){ a.length=0; return 7; }}); a",
      "game.use(game)", "game.use({})", "game.use(null)", "game.use()", "var h=game.make(); game.use.call(h,h)", "game.use.call({}, game.make())", "game.make.call(null)",
      "var f=game.use; f(game.make())", "game.reward('5')", "game.reward(2**31)", "game.reward(1.5)", "game.reward(5n)", "game.reward({valueOf(){return 3}})", "game.gold=5", "game.nope()", "Object.setPrototypeOf(game, null); game.gold",
      "game.ask({toString(){ throw new Error('ts'); }})", "game.ask('a'); game.ask('b'); 1", "Promise.reject(new Error('lost')); 1", "(async()=>{ throw new Error('async lost'); })(); 2",
      "function r(){ return r(); } r()", "var s='a'; for(;;) s+=s;", "var a=[]; for(;;) a.push(new Array(1000));", "throw null", "throw {message:{toString(){throw 1}}}", "throw new Proxy({}, {get(){ throw new Error('p'); }})",
      "var e=new Error('m'); e.stack='    at x (\\n    at (native)\\n    at '; throw e", "var e=new Error('m\\n    at '); throw e", "console.log('a'.repeat(1<<20)); 1", "console.log({toString(){ throw new Error('log'); }})",
    };
    var seen=new SortedDictionary<string,int>();
    foreach(string code in scripts){
      var game=mk(); var s=start(game); string key;
      try { object r=s.Run(code,"t"); key="ok "+(r==null?"null":r.GetType().Name); }
      catch(ScriptError e){ key="ScriptError "+(e.Message.Length>60? e.Message.Substring(0,60):e.Message).Replace('\n',' '); }
      catch(Exception e){ key="!!! "+e.GetType().Name+" "+e.Message.Split('\n')[0]; }
      string after;
      try { s.Update(); s.Update(); object r=s.Run("1+1","t2"); after="then ok"; } catch(ScriptError e){ after="then ScriptError "+(e.Message.Length>50? e.Message.Substring(0,50):e.Message); } catch(Exception e){ after="then !!! "+e.GetType().Name+" "+e.Message.Split('\n')[0]; }
      Console.WriteLine((code.Length>70?code.Substring(0,70):code).PadRight(72)+" => "+key+" | "+after);
    }
  }
}
