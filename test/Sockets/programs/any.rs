// Ordinary Rust that listens, connects, lets guests in and lets go of all of it in any order, over the network of ../Net.cs. Argument: a seed. It says nothing but "end", three seconds after it has let go of the last one: an app that leaves out nine of ten frames needs more than half a second.
use std::io::{Read, Write};
use std::net::{SocketAddr, TcpListener, TcpStream};
use std::time::Duration;

struct Door {
    listens: TcpListener,
    at: SocketAddr,
    // Those who have knocked and are not in yet.
    guests: Vec<TcpStream>,
}

fn open(at: SocketAddr) -> Door {
    let listens = TcpListener::bind(at).expect("the place is free");
    Door { at: listens.local_addr().unwrap(), listens, guests: vec![] }
}

fn main() -> std::io::Result<()> {
    let mut x = std::env::args().nth(1).unwrap().parse::<u32>().unwrap().wrapping_mul(2654435761) | 1;
    let mut any = |n: usize| {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        x as usize % n
    };
    let (mut doors, mut pairs, mut outside) = (Vec::<Door>::new(), Vec::<(TcpStream, TcpStream)>::new(), Vec::<TcpStream>::new());
    for _ in 0..60 {
        let what = any(10);
        let i = any(doors.len().max(1));
        match what {
            0 if doors.len() < 2 => doors.push(open("127.0.0.1:0".parse().unwrap())),
            1 | 2 if i < doors.len() && doors[i].guests.len() < 2 => {
                let guest = TcpStream::connect(doors[i].at)?;
                doors[i].guests.push(guest);
            }
            3 | 4 if i < doors.len() && !doors[i].guests.is_empty() => {
                let (host, from) = doors[i].listens.accept()?;
                let k = doors[i].guests.iter().position(|g| g.local_addr().unwrap() == from).expect("one of ours");
                pairs.push((doors[i].guests.remove(k), host));
            }
            5 if i < doors.len() => {
                let Door { listens, at, guests } = doors.remove(i);
                drop(listens);
                // From now on nobody listens there, and somebody can.
                if any(2) == 0 {
                    assert!(TcpStream::connect(at).is_err(), "somebody listens there");
                }
                if any(2) == 0 {
                    doors.push(open(at));
                }
                outside.extend(guests);
            }
            6 if !pairs.is_empty() => {
                let (guest, host) = &mut pairs[0];
                host.write_all(b"hello")?;
                let mut b = [0; 5];
                guest.read_exact(&mut b)?;
                assert_eq!(&b, b"hello");
            }
            7 if !pairs.is_empty() => {
                let (guest, mut host) = pairs.remove(any(pairs.len()));
                drop(guest);
                if any(2) == 0 {
                    assert_eq!(host.read(&mut [0])?, 0);
                }
            }
            // Nobody let them in, and nobody will.
            8 => {
                for mut one in outside.drain(..) {
                    assert!(matches!(one.read(&mut [0]), Ok(0) | Err(_)));
                }
            }
            _ => std::thread::sleep(Duration::from_millis(any(150) as u64)),
        }
        if pairs.len() > 2 {
            pairs.remove(0);
        }
    }
    drop((doors, pairs, outside));
    std::thread::sleep(Duration::from_millis(3000));
    println!("end");
    Ok(())
}
