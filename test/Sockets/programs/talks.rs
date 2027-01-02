// Ordinary Rust with the connections of its standard library, against the server of ../Program.cs: the first letter says what it does. Arguments: its places for TCP and for UDP.
use std::io::{BufRead, BufReader, Read, Write};
use std::net::{TcpListener, TcpStream, UdpSocket};
use std::time::Duration;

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

    for (letter, what) in [("G", "goes away"), ("R", "resets")] {
        let mut s = TcpStream::connect(tcp)?;
        s.write_all(letter.as_bytes())?;
        println!("{what}: {:?}", s.read(&mut [0; 9]).map_err(|e| e.kind()));
    }
    let nobody = TcpListener::bind("127.0.0.1:0")?.local_addr()?;
    println!("nobody listens: {:?}", TcpStream::connect(nobody).unwrap_err().kind());
    println!("no such name: {}", TcpStream::connect("nobody.invalid:80").is_err());

    let listens = TcpListener::bind("127.0.0.1:0")?;
    let guest = TcpStream::connect(listens.local_addr()?)?;
    let (host, from) = listens.accept()?;
    writeln!(&host, "welcome")?;
    drop(host);
    let mut text = String::new();
    (&guest).read_to_string(&mut text)?;
    print!("{text}");
    println!("the guest: {}", from == guest.local_addr()?);

    // Somebody waits for an answer, gives up and goes. The other side hears it, though nothing ever came.
    let guest = TcpStream::connect(listens.local_addr()?)?;
    let (mut host, _) = listens.accept()?;
    guest.set_read_timeout(Some(Duration::from_millis(50)))?;
    println!("gives up: {:?}", (&guest).read(&mut [0]).unwrap_err().kind());
    drop(guest);
    println!("and goes: {:?}", host.read(&mut [0])?);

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
