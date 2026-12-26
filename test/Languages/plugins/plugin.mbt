///|
fn luck(most : Int) -> Int = "game" "luck"

///|
#export_name("damage")
pub fn damage(attack : Int, armor : Int) -> Int {
  let mut all = 0
  let hits = []
  for i = 0; i < 3; i = i + 1 {
    let hit = attack - armor + luck(6)
    let hit = if hit < 1 { 1 } else { hit }
    hits.push(hit.to_string())
    all = all + hit
  }
  println("Treffer: " + hits.join(", "))
  all
}
