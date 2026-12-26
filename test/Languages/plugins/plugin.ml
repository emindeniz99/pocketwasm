external luck : int -> int = "game_luck"
external damage_is : (int -> int -> int) -> unit = "game_damage"

let damage attack armor =
  let hits = List.init 3 (fun _ -> max 1 (attack - armor + luck 6)) in
  print_endline ("Treffer: " ^ String.concat ", " (List.map string_of_int hits));
  List.fold_left ( + ) 0 hits

let () = damage_is damage
