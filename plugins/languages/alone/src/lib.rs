//! Numbers as texts in the way of JavaScript and Dart, and back, for host.wat. The same as ../../Numbers.cs, which does it in C#.
use std::cell::UnsafeCell;

struct Room(UnsafeCell<Vec<u16>>);
// One module, one thread.
unsafe impl Sync for Room {}
static ROOM: Room = Room(UnsafeCell::new(Vec::new()));
static PARSED: Room = Room(UnsafeCell::new(Vec::new()));

#[allow(clippy::mut_from_ref)]
fn all() -> &'static mut Vec<u16> {
    unsafe { &mut *ROOM.0.get() }
}

/// Room for so many bytes, where host.wat writes a text.
#[no_mangle]
extern "C" fn room(bytes: u32) -> *mut u16 {
    let r = all();
    r.clear();
    r.resize(bytes as usize / 2 + 1, 0);
    r.as_mut_ptr()
}

/// Where the last answer stands.
#[no_mangle]
extern "C" fn place() -> *const u16 {
    all().as_ptr()
}

// One byte for each letter.
fn say(text: &str) -> u32 {
    let r = all();
    r.clear();
    for two in text.as_bytes().chunks(2) {
        r.push(two[0] as u16 | (*two.get(1).unwrap_or(&0) as u16) << 8);
    }
    text.len() as u32
}

/// Digits without a point, and the power of ten of the first one: the fewest that mean the number again.
fn shortest(x: f64) -> (String, i32) {
    let s = format!("{:e}", x.abs());
    let (digits, power) = s.split_once('e').unwrap();
    (digits.replace('.', ""), power.parse().unwrap())
}

fn special(x: f64) -> Option<&'static str> {
    if x.is_nan() {
        Some("NaN")
    } else if x.is_infinite() {
        Some(if x > 0.0 { "Infinity" } else { "-Infinity" })
    } else {
        None
    }
}

fn sign(x: f64) -> &'static str {
    if x < 0.0 {
        "-"
    } else {
        ""
    }
}

fn with_power(x: f64, digits: &str, power: i32) -> String {
    let point = if digits.len() > 1 { "." } else { "" };
    format!("{}{}{point}{}e{}{}", sign(x), &digits[..1], &digits[1..], if power < 0 { '-' } else { '+' }, power.abs())
}

fn script(x: f64) -> String {
    if let Some(s) = special(x) {
        return s.into();
    }
    if x == 0.0 {
        return "0".into();
    }
    let (digits, power) = shortest(x);
    if !(-6..21).contains(&power) {
        return with_power(x, &digits, power);
    }
    if power < 0 {
        return format!("{}0.{}{digits}", sign(x), "0".repeat(-power as usize - 1));
    }
    let whole = power as usize + 1;
    if digits.len() <= whole {
        format!("{}{digits}{}", sign(x), "0".repeat(whole - digits.len()))
    } else {
        format!("{}{}.{}", sign(x), &digits[..whole], &digits[whole..])
    }
}

/// toString of Dart, which writes 1.0 where JavaScript writes 1.
#[no_mangle]
extern "C" fn text(x: f64) -> u32 {
    if x == 0.0 && x.is_sign_negative() {
        return say("-0.0");
    }
    let s = script(x);
    say(&if s.contains(['.', 'e', 'N', 'I']) { s } else { s + ".0" })
}

/// All digits before the point, and all behind it: a double is a whole number times a power of two, so they end.
fn exact(x: f64) -> (Vec<u8>, usize) {
    let s = format!("{:.1100}", x.abs());
    let point = s.find('.').unwrap();
    (s.bytes().filter(|&b| b != b'.').collect(), point)
}

/// Cuts behind so many digits; a half goes up. Whether there is one more digit in front now.
fn cut(digits: &mut Vec<u8>, count: usize) -> bool {
    let up = digits[count] >= b'5';
    digits.truncate(count);
    if !up {
        return false;
    }
    for d in digits.iter_mut().rev() {
        if *d != b'9' {
            *d += 1;
            return false;
        }
        *d = b'0';
    }
    digits.insert(0, b'1');
    true
}

fn point(digits: &[u8], at: usize) -> String {
    let s = std::str::from_utf8(digits).unwrap();
    if at == s.len() {
        s.into()
    } else {
        format!("{}.{}", &s[..at], &s[at..])
    }
}

fn to_fixed(x: f64, count: u32) -> String {
    if x.is_nan() || x.abs() >= 1e21 {
        return script(x);
    }
    let (mut digits, mut whole) = exact(x);
    if cut(&mut digits, whole + count as usize) {
        whole += 1;
    }
    sign(x).to_string() + &point(&digits, whole)
}

#[no_mangle]
extern "C" fn fixed(x: f64, count: u32) -> u32 {
    say(&to_fixed(x, count))
}

/// The power, and so many digits.
fn rounded(x: f64, count: usize) -> (Vec<u8>, i32) {
    let (digits, whole) = exact(x);
    let first = digits.iter().position(|&d| d != b'0').unwrap_or(whole - 1);
    let mut power = whole as i32 - 1 - first as i32;
    let mut r = digits[first..].to_vec();
    r.resize(r.len().max(count + 1), b'0');
    if cut(&mut r, count) {
        r.pop();
        power += 1;
    }
    (r, power)
}

/// count: digits behind the point, or below 0 for as many as the number needs.
#[no_mangle]
extern "C" fn exponential(x: f64, count: i32) -> u32 {
    if let Some(s) = special(x) {
        return say(s);
    }
    if count < 0 {
        let (digits, power) = shortest(x);
        return say(&with_power(x, &digits, power));
    }
    let (digits, power) = rounded(x, count as usize + 1);
    say(&with_power(x, std::str::from_utf8(&digits).unwrap(), power))
}

#[no_mangle]
extern "C" fn precision(x: f64, count: i32) -> u32 {
    if let Some(s) = special(x) {
        return say(s);
    }
    let (digits, power) = rounded(x, count as usize);
    if power < -6 || power >= count {
        return say(&with_power(x, std::str::from_utf8(&digits).unwrap(), power));
    }
    say(&to_fixed(x, (count - 1 - power) as u32))
}

/// The number that the text means, and parsed() says whether it is one.
#[no_mangle]
extern "C" fn parse(length: u32) -> f64 {
    let text = String::from_utf16_lossy(&all()[..length as usize]);
    let text = text.trim();
    let bare = text.strip_prefix(['+', '-']).unwrap_or(text);
    let x = match bare {
        "Infinity" => Some(f64::INFINITY),
        "NaN" => Some(f64::NAN),
        _ if bare.bytes().all(|b| b.is_ascii_digit() || b".eE+-".contains(&b)) => bare.parse().ok(),
        _ => None,
    };
    let is = unsafe { &mut *PARSED.0.get() };
    is.clear();
    if x.is_some() {
        is.push(1);
    }
    let x = x.unwrap_or(f64::NAN);
    if text.starts_with('-') {
        -x
    } else {
        x
    }
}

#[no_mangle]
extern "C" fn parsed() -> u32 {
    unsafe { (*PARSED.0.get()).len() as u32 }
}

/// All letters large or small. Gives how many characters there are then.
#[no_mangle]
extern "C" fn change(length: u32, up: u32) -> u32 {
    let r = all();
    let mut to = Vec::with_capacity(length as usize);
    for one in char::decode_utf16(r[..length as usize].iter().copied()) {
        let mut two = [0; 2];
        match one {
            Ok(c) if up != 0 => c.to_uppercase().for_each(|c| to.extend_from_slice(c.encode_utf16(&mut two))),
            Ok(c) => c.to_lowercase().for_each(|c| to.extend_from_slice(c.encode_utf16(&mut two))),
            Err(half) => to.push(half.unpaired_surrogate()),
        }
    }
    *r = to;
    r.len() as u32
}

#[no_mangle]
extern "C" fn math(which: u32, x: f64) -> f64 {
    match which {
        0 => x.sin(),
        1 => x.cos(),
        2 => x.tan(),
        3 => x.asin(),
        4 => x.acos(),
        5 => x.atan(),
        6 => x.exp(),
        _ => x.ln(),
    }
}

#[no_mangle]
extern "C" fn math2(which: u32, x: f64, y: f64) -> f64 {
    if which == 0 {
        // A power of 1 and the power 0 are 1, whatever the other one is.
        x.powf(y)
    } else {
        x.atan2(y)
    }
}
