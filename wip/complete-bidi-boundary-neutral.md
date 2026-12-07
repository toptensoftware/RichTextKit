# Bidi: boundary neutrals (ZWJ, ZWNJ, soft hyphen) get the wrong level

Status: Complete

## Description
In a right-to-left paragraph a ZWJ emoji sequence (such as the family
U+1F468 U+200D U+1F469 U+200D U+1F467 U+200D U+1F466) is split into font
runs with different directions, so HarfBuzz can't form the ligature. Find
the cause, fix it and add tests.

Branch: `bidi-boundary-neutral`, cut from `main`. It doesn't depend on the
`emoji-typeface` branch.

## Notes
**Cause.** UAX #9 rule X9 removes the embedding controls and every boundary
neutral (BN) before the W, N and I rules run. `Bidi` does this with a map
(`BuildX9RemovalMap`) and gives the removed characters the level of the
character before them afterwards (`AssignLevelsToCodePointsRemovedByX9`).
Both are skipped as an optimisation when the data has no embeddings and no
isolates. `BidiData.Init` set `HasEmbeddings` only for LRE, RLE, LRO, RLO
and PDF, not for BN. So in text whose only X9 character is a BN, the BN was
never removed and went through the rules as an ordinary character:

- N1/N2: BN isn't a neutral, so it ends a sequence of neutrals. A neutral
  between two BNs has "BN" on both sides and N1 resolves it to BN.
- I1/I2: BN isn't R, so at an odd level it goes up one level (RTL paragraph:
  R BN R gives 1 2 1). At an even level it stays put while R goes up one
  (LTR paragraph: R BN R gives 1 0 1).
- W4/W5: a BN between a number and its separator or terminator stops the
  rule from seeing them as adjacent.

That matches the reported levels: the family at level 1 gives 1 2 2 2 2 2 1,
and with RLE/PDF around it (which sets `HasEmbeddings`) it is right.

**Who is affected.** Any text with a BN and no embedding or isolate
control, when there is RTL text around the BN: ZWJ (emoji sequences, Arabic
and Indic joining), ZWNJ (very common in Persian), soft hyphen and the
other default ignorables with Bidi_Class BN. In an LTR paragraph a Hebrew or
Persian word with a ZWNJ in it was cut into three runs (1 0 1), which also
puts its two halves in the wrong visual order.

**Why the conformance tests missed it.** `BidiTest.cs` calls `Process` with
`hasEmbeddings: null`, which `Bidi` treats as true. `BidiCharacterTest.cs`
goes through `BidiData`, but the data file marks BN levels as `x` (not
checked), and the code review found no line in it with one of the common BN
code points and no embedding or isolate control.

**Fix.** `BidiData.Init` sets the flag for every type rule X9 removes, using
`Bidi.IsRemovedByX9` (the one definition of that set). The flag is renamed
to say what it means: `HasEmbeddings` to `HasX9Removals` on `BidiData`, and
the matching parameter and field in `Bidi`.

**Files.**
- `Topten.RichTextKit/BidiAlgorithm/BidiData.cs` (`Init`)
- `Topten.RichTextKit/BidiAlgorithm/Bidi.cs` (flag name and comment only)
- `Topten.RichTextKit.Test/BidiBoundaryNeutralTests.cs` (new, 31 cases; 23
  fail on `main`, the rest guard behaviour that was already right)
- `CHANGELOG.md`, `releasenotes.txt`

**Running the tests on this machine.** Only the .NET 10 runtime is
installed, so `dotnet test` stops with "You must install or update .NET".
Setting `DOTNET_ROLL_FORWARD=Major` for the command runs the net8.0 tests on
it.

**Not fixed here: emoji newer than the Unicode data.** The same symptom has
a second, separate cause. `BuildUnicodeData/UnicodeData.txt` is Unicode 12
(it has U+1FA70 ballet shoes, E12.0, but not U+1F90C pinched fingers,
E13.0), and `BidiClasses.trie` gives every code point not in it the class L.
In an RTL paragraph an emoji added since then gets level 2, while a skin
tone modifier or a ZWJ-joined older emoji next to it resolves to level 1, so
they are split. Examples: U+1FAF1 U+1F3FB (rightwards hand, light skin
tone) and U+1F9D1 U+200D U+1FAEF U+200D U+1F9D1.

Found by running the `emoji-typeface` branch's
`TextBlockShapesEveryEmojiInEmojiFont` with `BaseDirection = RTL` and this
fix: 150 of 4982 emoji still came back as more than one run, every one of
them with a code point from Unicode 13 or later. That change to the test
isn't on this branch, as the test file and `emoji-test.txt` only exist on
`emoji-typeface`.

Fixing it means updating the Unicode data files and regenerating the tries,
which also changes line break, grapheme and word boundary classes (and the
generator doesn't know the line break classes added in Unicode 15.1), so it
is a job of its own.

**Code review (after the first commit).** No defect found. Acted on: tests
for the text direction override path, a BN first in a paragraph, beside
whitespace and a tab, rules W4 and N0, several BNs in a row and an emoji
tag sequence; a check that the font joined the family at all; and wording
in comments, the changelog and these notes. Left open:

- `BidiData.InsertIsolates` turns a stray PDI inside an override into a BN
  without setting `HasX9Removals`. Safe today, as that paragraph always has
  an inserted isolate.
- A BN directly before right-to-left text at a direction boundary (ZWJ then
  an Arabic letter at the start of a left-to-right paragraph) is in the run
  before the letter. Same as before the fix, and what section 5.2 says.
- One BN anywhere puts every paragraph of the block on the X9 path. Being
  looked into separately.
- Not from this change: `SetPairedBracketDirection` in `Bidi.cs` writes to
  `_runOriginalTypes` in its first loop where its second writes to
  `_runResolvedTypes`. It looks like a typo and changes the caller's data.

## Flagged assumptions
- Renamed the internal `HasEmbeddings` flag rather than keeping the name
  with a wider meaning. `Bidi` and `BidiData` are internal, so this isn't a
  public API change.
- The `TextBlock` tests use whatever font the machine's fallback picks for
  the emoji, so they compare the RTL layout with the LTR one (same glyphs,
  one run) instead of expecting a named font.
- A BN takes the level of the character before it, or the paragraph level
  if it is first. That is what `Bidi` already did for text with embeddings
  and what UAX #9 section 5.2 says for implementations that keep BNs, and
  it keeps a trailing ZWJ in the run of the letter it joins to. The level
  of a BN directly before a tab or paragraph separator is the one case left
  to the implementation (`Bidi` applies rule L1 first and then this), so the
  test for it doesn't check that level.
- The changelog entry cites no PR number, as there isn't one yet.

## Plan
- [x] 1. Add failing tests: resolved levels through `BidiData` + `Bidi` for
      BN in RTL and LTR paragraphs, and `TextBlock` tests that text with a
      BN keeps one direction and that the family emoji is shaped the same
      in an RTL paragraph as in an LTR one.
- [x] 2. Fix `BidiData.Init` and rename the flag. Build, run all tests.
- [x] 3. Add the fix to `CHANGELOG.md` and `releasenotes.txt`.
- [x] 4. Add the test cases and wording fixes from the code review.
