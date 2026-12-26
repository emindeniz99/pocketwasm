// What a program for threads does on one: locks, atomics, a thread that may start or not, and by its argument
//   wait: a wait with a time. join: threads whose results it waits for. ask: a thread that waits for an answer of the main one.
use std::sync::mpsc::channel;
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::{Arc, Condvar, Mutex, Once, RwLock};
use std::time::{Duration, Instant};
static COUNT: AtomicU64 = AtomicU64::new(0);
static ONCE: Once = Once::new();
fn main() {
    let shared = Arc::new(Mutex::new(vec![1, 2, 3]));
    for i in 0..1000 { shared.lock().unwrap().push(i); COUNT.fetch_add(i, Ordering::SeqCst); }
    ONCE.call_once(|| println!("once"));
    let lock = RwLock::new(5); { let _a = lock.read().unwrap(); let _b = lock.read().unwrap(); } *lock.write().unwrap() += 1;
    println!("{} {} {}", shared.lock().unwrap().len(), COUNT.load(Ordering::SeqCst), lock.read().unwrap());
    match std::thread::Builder::new().spawn(|| println!("a thread")) {
        Ok(t) => { t.join().unwrap(); println!("joined"); }
        Err(e) => println!("no thread: {}", e),
    }
    match std::env::args().nth(1).as_deref() {
        Some("wait") => {
            let (m, c) = (Mutex::new(false), Condvar::new());
            let from = Instant::now();
            let (_g, r) = c.wait_timeout(m.lock().unwrap(), Duration::from_millis(50)).unwrap();
            println!("timed out: {}, after 50 ms or more: {}", r.timed_out(), from.elapsed() >= Duration::from_millis(50));
        }
        Some("join") => {
            let (to, from) = channel();
            let all: Vec<_> = (1..=4u64).map(|i| {
                let (shared, to) = (shared.clone(), to.clone());
                std::thread::spawn(move || {
                    for k in 0..1000 { shared.lock().unwrap().push(k); COUNT.fetch_add(i, Ordering::SeqCst); }
                    to.send(i * i).unwrap();
                    i
                })
            }).collect();
            drop(to);
            let sent: u64 = from.iter().sum();
            let joined: u64 = all.into_iter().map(|t| t.join().unwrap()).sum();
            println!("{} {} {} {}", shared.lock().unwrap().len(), COUNT.load(Ordering::SeqCst), sent, joined);
        }
        Some("ask") => {
            let (question, asked) = channel();
            let (answer, answered) = channel();
            let t = std::thread::spawn(move || { question.send(6).unwrap(); let x: i32 = answered.recv().unwrap(); x + 1 });
            let q: i32 = asked.recv().unwrap();
            answer.send(q * 7).unwrap();
            println!("{}", t.join().unwrap());
        }
        _ => {}
    }
    println!("end");
}
