// words.js in Zig.
const std = @import("std");

const Entry = struct { word: []const u8, count: u32 };

fn number(text: []const u8) error{NoNumber}!u32 {
    return std.fmt.parseInt(u32, text, 10) catch error.NoNumber;
}

fn before(_: void, a: Entry, b: Entry) bool {
    return if (a.count != b.count) a.count > b.count else std.mem.lessThan(u8, a.word, b.word);
}

pub fn main(init: std.process.Init) !void {
    const memory = init.arena.allocator();
    var buffer: [1024]u8 = undefined;
    var stdout = std.Io.File.stdout().writer(init.io, &buffer);
    const out = &stdout.interface;
    var counts: std.StringHashMapUnmanaged(u32) = .empty;
    var x: u64 = 1;
    for (0..20000) |_| {
        x = x * 16807 % 2147483647;
        const word = try std.fmt.allocPrint(memory, "w{d}", .{x % 500});
        const e = try counts.getOrPutValue(memory, word, 0);
        e.value_ptr.* += 1;
    }
    var all: std.ArrayList(Entry) = .empty;
    var each = counts.iterator();
    while (each.next()) |e| try all.append(memory, .{ .word = e.key_ptr.*, .count = e.value_ptr.* });
    std.mem.sort(Entry, all.items, {}, before);
    for (all.items[0..3]) |e| try out.print("{s} {d}\n", .{ e.word, e.count });
    var hash: usize = 0;
    for (all.items) |e| hash = (hash * 31 + e.count * e.word.len) % 1000003;
    try out.print("{d} words, hash {d}\n", .{ all.items.len, hash });
    for ([_][2][]const u8{ .{ "12", "30" }, .{ "12x", "0" } }) |pair| {
        const a = number(pair[0]) catch {
            try out.print("no number: {s}\n", .{pair[0]});
            continue;
        };
        try out.print("{d}\n", .{a + try number(pair[1])});
    }
    try out.print("Grüße ✓\n", .{});
    try out.flush();
}
