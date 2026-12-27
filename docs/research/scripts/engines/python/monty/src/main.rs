//! Runs the script that comes as input.
use monty::MontyRun;
use monty_types::CompileOptions;

fn main() {
    let code = std::io::read_to_string(std::io::stdin()).unwrap();
    if let Err(e) = MontyRun::new(code, "game.py", vec![], CompileOptions::default()).and_then(|mut run| run.run_no_limits(vec![])) {
        println!("{e}");
    }
}
