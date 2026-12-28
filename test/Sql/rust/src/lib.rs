// The database of the game for a compiled plugin, with what wit-bindgen makes of db.wit. Each function gives the line of the first check that fails, or 0.
wit_bindgen::generate!({ path: "../files/db.wit", world: "guest" });
use guest::db::db::{self, SqlValues};

macro_rules! check {
    ($($x:expr;)*) => { $(if !($x) { return line!() as i32; })* 0 };
}

fn none() -> SqlValues {
    SqlValues { kinds: String::new(), wholes: vec![], numbers: vec![], texts: vec![], bytes: vec![] }
}

fn whole(n: i64) -> SqlValues {
    SqlValues { kinds: "w".into(), wholes: vec![n], ..none() }
}

#[no_mangle]
pub extern "C" fn reads() -> i32 {
    let best = db::table("SELECT id, name, level FROM hero WHERE level > ? ORDER BY level DESC", &whole(80)).unwrap();
    let all = SqlValues { kinds: "nwftb".into(), wholes: vec![i64::MIN], numbers: vec![0.5], texts: vec!["größt ⚔".into()], bytes: vec![vec![0, 255]] };
    let same = db::table("SELECT ? AS a, ? AS b, ? AS c, ? AS d, ? AS e", &all).unwrap();
    let empty = db::table("SELECT id FROM hero WHERE id < 0", &none()).unwrap();
    check! {
        db::version() >= 3019003;
        best.columns == ["id", "name", "level"];
        best.values.kinds == "wtwwtwwtw";
        best.values.wholes == [5, 95, 10, 90, 15, 85];
        best.values.texts == ["hero 5", "hero 10", "hero 15"];
        format!("{:?}", same.values) == format!("{all:?}");
        empty.columns.is_empty() && empty.values.kinds.is_empty();
        db::table("SELECT * FROM nobody", &none()).unwrap_err() == "no such table: nobody";
        db::table("DELETE FROM hero", &none()).unwrap_err() == "SQL begins with SELECT, WITH, VALUES here";
        db::table("SELECT ?", &SqlValues { kinds: "t".into(), ..none() }).unwrap_err() == "the kinds do not fit the values: t";
        db::table("SELECT ?", &SqlValues { kinds: "ww".into(), wholes: vec![1], ..none() }).unwrap_err() == "the kinds do not fit the values: ww";
        db::table("SELECT ?", &SqlValues { kinds: "x".into(), ..none() }).unwrap_err() == "the kinds do not fit the values: x";
        db::change("DELETE FROM hero WHERE id = 1", &none()).unwrap_err() == "this game lets guests only read its database";
    }
}

#[no_mangle]
pub extern "C" fn writes() -> i32 {
    check! {
        db::change("UPDATE hero SET level = 0 WHERE id <= ?", &whole(5)) == Ok(5);
        db::change("UPDATE hero SET level = 1", &none()).unwrap_err() == "it changes 20 rows, and 5 are allowed. Is a WHERE missing?";
        db::table("SELECT sum(level) FROM hero WHERE id <= 5", &none()).unwrap().values.wholes == [0];
    }
}
