// For the tests: the door asks the test before each change of a file, and says what happened after it. The game's function Read answers: no bytes go on, 1 the device is full, 2 a write is half there and the device is gone, 3 it is gone, 4 it writes and does not say that it is on the disk, 5 the same, and it forgets what was not there yet, as Linux does.
static i64 door(int what, int a, i64 at, u32 p, u32 length, int whose) {
	static u8 answer[8]; static i64 said[4];
	int stops = 0;
	if (what >= WRITE) stops = c_door(STREAM_READ, 0, 0, (u32)answer, 8, 0);
	if (stops == 1 && what == WRITE) return -51;
	if (stops > 3 && what == SIZE && at == -2) { if (stops == 5) { said[0] = 99; said[1] = a; c_door(STREAM_WRITE, 100, 0, (u32)said, 32, 0); } return -29; }
	if (stops == 2 && what == WRITE && length > 1) length /= 2;
	i64 r = stops == 3 ? -29 : c_door(what, a, at, p, length, whose);
	if (what >= WRITE && stops != 3) { said[0] = what; said[1] = a; said[2] = at; said[3] = length; c_door(STREAM_WRITE, 100, 0, (u32)said, 32, 0); }
	return stops == 2 ? -29 : r;
}
