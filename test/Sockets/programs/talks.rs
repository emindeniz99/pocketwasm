// Ordinary Rust with the connections of its standard library, against the server of ../Program.cs: the first letter says what it does. Arguments: its places for TCP and for UDP.
use std::io::{BufRead, BufReader, Read, Write};
use std::net::{TcpListener, TcpStream, UdpSocket};
use std::time::Duration;

// How a call to a place ends where nobody listens. The system may give the caller the place that it calls, which was free a moment ago: then it talks to itself, and calls again.
fn nobody(at: std::net::SocketAddr) -> std::io::ErrorKind {
    loop {
        match TcpStream::connect(at) {
            Err(e) => return e.kind(),
            Ok(s) => assert_eq!(s.local_addr().unwrap(), at, "somebody listens there"),
        }
    }
}

fn main() -> std::io::Result<()> {
    let places: Vec<String> = std::env::args().collect();
    let (tcp, udp) = (&places[1], &places[2]);

    let one = TcpStream::connect(tcp)?;
    let two = TcpStream::connect(tcp)?;
    writeln!(&one, "one")?;
    writeln!(&two, "two")?;
    for s in [&two, &one] {
        println!("{}", BufReader::new(s).lines().next().unwrap()?);
    }
    println!("{} {}", one.peer_addr()?.ip(), one.local_addr()? == one.peer_addr()?);
    one.set_read_timeout(Some(Duration::from_millis(50)))?;
    println!("no answer: {:?}", (&one).read(&mut [0]).unwrap_err().kind());
    drop(two);

    // The server reads nothing for a second, and gives back then.
    let slow = TcpStream::connect(tcp)?;
    let much: Vec<u8> = std::iter::once(b'S').chain((1..300_000).map(|i| (i * 7 + i / 256) as u8)).collect();
    (&slow).write_all(&much)?;
    slow.shutdown(std::net::Shutdown::Write)?;
    let mut back = Vec::new();
    (&slow).read_to_end(&mut back)?;
    println!("{} bytes, the same: {}", back.len(), back == much);
    // More than the system keeps, so that a write has to wait and goes on where it was.
    let full = TcpStream::connect(tcp)?;
    (&full).write_all(&vec![b'C'; 12 << 20])?;
    full.shutdown(std::net::Shutdown::Write)?;
    println!("{} of {} bytes came", std::io::read_to_string(&full)?, 12 << 20);
    drop((slow, full));

    for (letter, what) in [("G", "goes away"), ("R", "resets")] {
        let mut s = TcpStream::connect(tcp)?;
        s.write_all(letter.as_bytes())?;
        println!("{what}: {:?}", s.read(&mut [0; 9]).map_err(|e| e.kind()));
    }
    // The listener goes at the end of this line.
    let at = TcpListener::bind("127.0.0.1:0")?.local_addr()?;
    println!("nobody listens: {:?}", nobody(at));
    println!("no such name: {}", TcpStream::connect("nobody.invalid:80").unwrap_err().to_string().starts_with("failed to lookup"));

    let listens = TcpListener::bind("127.0.0.1:0")?;
    let guest = TcpStream::connect(listens.local_addr()?)?;
    let (host, from) = listens.accept()?;
    writeln!(&host, "welcome")?;
    drop(host);
    let mut text = String::new();
    (&guest).read_to_string(&mut text)?;
    print!("{text}");
    println!("the guest: {}", from == guest.local_addr()?);

    // One knocks before anybody asks for guests, and the next one while the first is served. The plugin lets them in, and waits with each until the program takes it.
    let listens = {
        let early = TcpStream::connect(listens.local_addr()?)?;
        std::thread::sleep(Duration::from_millis(300));
        let (mut host, _) = listens.accept()?;
        let next = TcpStream::connect(listens.local_addr()?)?;
        std::thread::sleep(Duration::from_millis(300));
        host.write_all(b"early")?;
        println!("the early one: {}", (&early).read(&mut [0; 9])?);
        listens.accept()?;
        println!("the next one: {}", (&next).read(&mut [0])?);
        // A program goes, and somebody knocks. Nobody is in its place then.
        let (at, _guest) = (listens.local_addr()?, TcpStream::connect(listens.local_addr()?)?);
        std::thread::sleep(Duration::from_millis(300));
        drop(listens);
        println!("closed: {:?}", nobody(at));
        TcpListener::bind("127.0.0.1:0")?
    };

    // Somebody waits for an answer, gives up and goes. The other side hears it, though nothing ever came.
    let guest = TcpStream::connect(listens.local_addr()?)?;
    let (mut host, _) = listens.accept()?;
    guest.set_read_timeout(Some(Duration::from_millis(50)))?;
    println!("gives up: {:?}", (&guest).read(&mut [0]).unwrap_err().kind());
    drop(guest);
    println!("and goes: {:?}", host.read(&mut [0])?);
    drop((host, listens));
    // Each leaves its place soon after, or the app has no room for the next one.
    for _ in 0..12 {
        let guest = TcpStream::connect(tcp)?;
        guest.set_read_timeout(Some(Duration::from_millis(5)))?;
        let _ = (&guest).read(&mut [0]);
        drop(guest);
        std::thread::sleep(Duration::from_millis(30));
    }

    let packets = UdpSocket::bind("127.0.0.1:0")?;
    packets.send_to(b"a packet", udp)?;
    let mut b = [0; 2000];
    let (count, from) = packets.recv_from(&mut b)?;
    println!("{} from there: {}", String::from_utf8_lossy(&b[..count]), from.to_string() == *udp);
    packets.connect(udp)?;
    packets.send(&[7; 1400])?;
    println!("{}", packets.recv(&mut b)?);

    // Nobody closes this one.
    std::mem::forget(one);
    Ok(())
}
