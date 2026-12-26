(* words.js in OCaml. *)
let number text = match int_of_string_opt text with Some n -> n | None -> failwith ("no number: " ^ text)

let () =
  let counts = Hashtbl.create 16 in
  let x = ref 1L in
  for _ = 1 to 20000 do
    x := Int64.rem (Int64.mul !x 16807L) 2147483647L;
    let word = "w" ^ Int64.to_string (Int64.rem !x 500L) in
    Hashtbl.replace counts word (1 + Option.value ~default:0 (Hashtbl.find_opt counts word))
  done;
  let all = List.of_seq (Hashtbl.to_seq counts) |> List.sort (fun (a, m) (b, n) -> if m <> n then compare n m else compare a b) in
  List.iteri (fun i (word, count) -> if i < 3 then Printf.printf "%s %d\n" word count) all;
  let hash = List.fold_left (fun hash (word, count) -> ((hash * 31) + (count * String.length word)) mod 1000003) 0 all in
  Printf.printf "%d words, hash %d\n" (List.length all) hash;
  (try
     Printf.printf "%d\n" (number "12" + number "30");
     Printf.printf "%d\n" (number "12x")
   with Failure message -> print_endline message);
  print_endline "Grüße ✓"
