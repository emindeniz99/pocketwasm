// Takes the types out of a script in TypeScript, and leaves each line and each column where it is. It checks no type.
// The module asks its host for nothing: room(length) gives a place for the text, strip(place, length) is 0 when text() and length() are the script in JavaScript,
// and 1 when they are what is wrong, a line for each: "3:7: what to do". Take a new instance for each script, for nothing is given back.
// Beside the types, a script for an engine is one file: "export {}", with which many begin a file, goes away too, and other imports and exports are an error here and not first in the game.
use std::sync::{Arc, Mutex};
use swc_common::{
    BytePos, FileName, SourceMap, Span, Spanned,
    errors::{DiagnosticBuilder, Emitter, Handler},
    sync::Lrc,
};
use swc_ecma_ast::{Decl, DefaultDecl, ImportSpecifier, ModuleDecl, ModuleItem};
use swc_ecma_parser::{Parser, StringInput, Syntax, TsSyntax, lexer::Lexer};
use swc_ts_fast_strip::{Mode, Options, operate};

static SAID: Mutex<String> = Mutex::new(String::new());

#[unsafe(no_mangle)]
pub extern "C" fn room(length: usize) -> *mut u8 {
    Box::leak(vec![0u8; length].into_boxed_slice()).as_mut_ptr()
}

#[unsafe(no_mangle)]
pub extern "C" fn strip(place: *mut u8, length: usize) -> u32 {
    let text = String::from_utf8_lossy(unsafe { std::slice::from_raw_parts(place, length) }).into_owned();
    let (wrong, said) = match javascript(text) {
        Ok(script) => (0, script),
        Err(lines) => (1, lines),
    };
    *SAID.lock().unwrap() = said;
    wrong
}

#[unsafe(no_mangle)]
pub extern "C" fn text() -> *const u8 {
    SAID.lock().unwrap().as_ptr()
}

#[unsafe(no_mangle)]
pub extern "C" fn length() -> usize {
    SAID.lock().unwrap().len()
}

struct Lines(Lrc<SourceMap>, Arc<Mutex<String>>);

impl Emitter for Lines {
    fn emit(&mut self, d: &mut DiagnosticBuilder<'_>) {
        let at = d.span.primary_span().map_or(BytePos(0), |s| s.lo);
        add(&self.0, &mut self.1.lock().unwrap(), at, plain(&d.message()));
    }
}

fn add(files: &SourceMap, to: &mut String, at: BytePos, what: &str) {
    let (line, column) = if at.0 == 0 {
        (1, 1)
    } else {
        let p = files.lookup_char_pos(at);
        // For JavaScript a letter of four bytes is two.
        let begin = p.file.analyze().lines[p.line - 1];
        let wide = p.file.analyze().multibyte_chars.iter().filter(|c| c.bytes == 4 && begin <= c.pos && c.pos < at).count();
        (p.line, p.col.0 + 1 + wide)
    };
    to.push_str(&format!("{line}:{column}: {what}\n"));
}

// What does not go away with the types, in words that say what to do.
fn plain(what: &str) -> &str {
    for (word, better) in [
        ("TypeScript enum", "an enum is more than a type, so it cannot be taken away. Write const Kind = { sword: 1, shield: 2 }, or a type such as \"sword\" | \"shield\""),
        ("namespace declaration", "a namespace is more than a type, so it cannot be taken away. Write const tools = { ... }"),
        ("parameter property", "private, public or readonly in the brackets of a constructor is more than a type. Write the field into the class, and set it in the constructor"),
        ("angle-bracket", "<Kind>value cannot be taken away. Write value as Kind"),
        ("import equals", FILES),
        ("export assignment", FILES),
    ] {
        if what.contains(word) {
            return better;
        }
    }
    what
}

const FILES: &str = "a script is one file here, without import and export. What stands at the top of a file is there for all scripts of the game: take the word export away, and run the other file first. import type works";

fn javascript(mut text: String) -> Result<String, String> {
    let files: Lrc<SourceMap> = Default::default();
    let mut wrong = String::new();
    // The second look costs as much as the first, so only for a script that has one of the words.
    if text.contains("import") || text.contains("export") {
        let file = files.new_source_file(FileName::Anon.into(), text.clone());
        let read = Parser::new_from(Lexer::new(syntax(), Default::default(), StringInput::from(&*file), None)).parse_module();
        let mut code = Vec::new();
        // A mistake in the text itself is said below.
        // From the last one to the first: what goes away can become shorter, and then all behind it has another place.
        for item in read.iter().flat_map(|m| &m.body).rev() {
            let ModuleItem::ModuleDecl(one) = item else { continue };
            match way(one) {
                Way::Type => {}
                Way::Nothing => blank(&mut text, one.span(), file.start_pos),
                Way::Code => code.push(one.span().lo),
            }
        }
        for at in code.into_iter().rev() {
            add(&files, &mut wrong, at, FILES);
        }
    }
    if !wrong.is_empty() {
        return Err(wrong);
    }
    let said = Arc::new(Mutex::new(String::new()));
    let handler = Handler::with_emitter(true, false, Box::new(Lines(files.clone(), said.clone())));
    let Syntax::Typescript(parser) = syntax() else { unreachable!() };
    let how = Options { module: None, filename: None, parser, mode: Mode::StripOnly, transform: None, deprecated_ts_module_as_error: None, source_map: false };
    operate(&files, &handler, text, how).map(|done| done.code).map_err(|e| {
        let lines = said.lock().unwrap().clone();
        if lines.is_empty() { format!("1:1: {}\n", e.message) } else { lines }
    })
}

fn syntax() -> Syntax {
    Syntax::Typescript(TsSyntax::default())
}

enum Way {
    Type,
    Nothing,
    Code,
}

fn way(one: &ModuleDecl) -> Way {
    let is_type = |d: &Decl| match d {
        Decl::TsInterface(_) | Decl::TsTypeAlias(_) => true,
        Decl::Class(c) => c.declare,
        Decl::Fn(f) => f.declare,
        Decl::Var(v) => v.declare,
        Decl::TsEnum(e) => e.declare,
        Decl::TsModule(m) => m.declare,
        _ => false,
    };
    match one {
        ModuleDecl::Import(i) if i.type_only => Way::Type,
        // import { type Offer } from "./offers" leaves an import of nothing.
        ModuleDecl::Import(i) if !i.specifiers.is_empty() && i.specifiers.iter().all(|s| matches!(s, ImportSpecifier::Named(n) if n.is_type_only)) => Way::Nothing,
        ModuleDecl::ExportNamed(e) if e.type_only => Way::Type,
        ModuleDecl::ExportNamed(e) if e.src.is_none() && e.specifiers.is_empty() => Way::Nothing,
        ModuleDecl::ExportAll(e) if e.type_only => Way::Type,
        ModuleDecl::ExportDecl(e) if is_type(&e.decl) => Way::Type,
        ModuleDecl::ExportDefaultDecl(e) if matches!(e.decl, DefaultDecl::TsInterfaceDecl(_)) => Way::Type,
        ModuleDecl::TsNamespaceExport(_) => Way::Type,
        _ => Way::Code,
    }
}

// Each line stays, and what follows stays a line of its own. As many blanks as JavaScript counts letters, so each column stays too.
fn blank(text: &mut String, span: Span, start: BytePos) {
    let (from, to) = ((span.lo - start).0 as usize, (span.hi - start).0 as usize);
    let mut made = String::from(";");
    for c in text[from..to].chars().skip(1) {
        match c {
            '\n' | '\r' | '\u{2028}' | '\u{2029}' => made.push(c),
            _ => made.extend(std::iter::repeat_n(' ', c.len_utf16())),
        }
    }
    text.replace_range(from..to, &made);
}
