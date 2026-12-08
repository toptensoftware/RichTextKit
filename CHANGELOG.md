# Changelog

All notable changes to RichTextKit. For versions before 0.6.170, see the
`b<version>` tags in the git history.

## Next release

## 0.7.178

### Fixed

- Text with a zero width joiner (U+200D), zero width non-joiner (U+200C),
  soft hyphen (U+00AD) or another boundary neutral character next to
  right-to-left text was split into runs with different directions. In a
  right-to-left paragraph a ZWJ emoji sequence such as the family 👨‍👩‍👧‍👦 was
  drawn as separate people. A Hebrew, Arabic or Persian word with one of
  these characters in it was shaped in pieces and, in a left-to-right
  paragraph, its two halves were drawn in the wrong order. Text with an
  embedding or override control in it, or with an isolate control in the
  same paragraph, wasn't affected (#150)

## 0.7.177

### Fixed

- Painting text with `Style.HaloBlur`, or with an `ImeInput` or `ImeConverted`
  underline, leaked native memory on every paint (#147)
- Characters in even-numbered Unicode planes (such as CJK Extension B, and
  the tag characters in the England, Scotland and Wales flag emoji) were
  decoded to the wrong code point and shown as missing glyphs (#148)
- Unpaired surrogates in text are now shown as U+FFFD (the replacement
  character). Before, they became invalid code points, a high surrogate
  swallowed the character after it, and a lone low surrogate threw off
  UTF-16 to UTF-32 offset mapping for the rest of the text

## 0.7.176

### Fixed

- Mixed-direction text with nested bidi levels was drawn in the wrong order,
  e.g. a number after right-to-left text in a left-to-right paragraph. Runs
  are now ordered by their bidi levels (UAX #9 rule L2) (#143)
- Text with a `Style.TextDirection` override could be resolved in the wrong
  direction, e.g. a right-to-left override in a left-to-right paragraph (#143)
- Trailing whitespace inside a `Style.TextDirection` override could be counted
  in the line width, affecting right and center alignment (#143)
- A `Style.TextDirection` override in the paragraph's own direction had no
  effect between opposite-direction text, e.g. a left-to-right override
  between Hebrew words in a left-to-right paragraph. The text on either side
  is now kept together, as with `<span dir="ltr">` in a browser (#144)
- Text with a `Style.TextDirection` could still be ordered wrongly in many
  mixed-direction cases, e.g. when part of it had a different style, or it was
  next to a number (#146)

### Changed

- Text with a `Style.TextDirection` is now laid out as a bidi isolate (LRI or
  RLI ... PDI), like `<span dir>` in a browser: its content is ordered on its
  own, and the text around it treats it as neutral. Consecutive runs with the
  same direction are one isolate, and it's shaped on its own, so e.g. Arabic
  inside it no longer joins to Arabic just outside it (#146)
- Each paragraph of a `TextBlock` (up to `\n`, `\r` or U+2029) is now ordered
  on its own, as UAX #9 requires. Before, the whole block was resolved as one
  paragraph, so text on one line could change the order of the next, e.g. a
  number at the start of a line followed the right-to-left text on the line
  before. **This can change the layout of existing multi-line text.** With
  `BaseDirection = Auto` the whole block still takes one direction from its
  first strong character (#146)
- **Breaking:** removed `BidiData.SaveTypes`, `BidiData.RestoreTypes` and
  `BidiData.Length`, and `Bidi.ResolveEmbeddingLevel` is now static. Call it
  as `Bidi.ResolveEmbeddingLevel(...)` instead of on an instance (#146)

## 0.6.175

### Fixed

- `TextRange.UpdateForEdit` turned a backward range (`Start > End`) into a
  forward one when the edit was inside it, moving the caret to the wrong end
  of the selection. It now keeps the range's direction (#141)

## 0.6.174

### Performance

- `TextBlock.Layout` allocates less memory on every layout: it reuses its
  lists for bidi runs (#134) and line breaks (#136), font fallback reuses one
  font per thread instead of creating one per run (#138), and font runs waiting
  to be shaped no longer allocate an object each (#140)

### Changed

- `FontFallback.GetFontRuns` still returns its runs lazily, but now works them
  all out on the first `MoveNext` rather than one at a time. Only a custom
  `ICharacterMatcher` with side effects could notice (#138)

## 0.6.173

### Fixed

- Relayout no longer leaves each font run's native font and text blob for the
  garbage collector to finalize; they're disposed when the run is reused (#132)

## 0.6.172

### Added

- `TextPaintOptions.ConfigurePaint`: a callback to change the paint each text
  run (and its halo) is drawn with. For example, draw a fast blurred drop
  shadow by painting the block once with a shadow color and blur mask filter,
  instead of using a `SaveLayer` (#130)

## 0.6.171

### Fixed

- `TextBlock.MeasuredOverhang` measured the wrong glyphs for any run after a
  composed character or ligature (#106)
- `StyleManager` could return a cached style with the wrong font width when
  the width was inherited from the current style (#108)
- `TextLine.HitTest` could throw for an empty trailing run (#112)
- `TextBlock.HitTestLine` threw if called before the block was laid out
- Text buffers grew by the exact amount needed instead of doubling, causing
  repeated reallocations (#104)
- `TextBlock.ResetPooledMemory` stopped the pools resetting returned objects

### Performance

- Font runs and lines are returned to their pools on relayout, not just on
  `Clear()` (#120)
- Font fallback disposes its `SKFont`s and allocates less per layout (#122)
- Text shaping reuses one HarfBuzz buffer per thread and no longer copies glyph
  data (#124)
- `TextBlock.Paint` reuses its paint context and paints, and no longer
  allocates per paint (#126)

### Other

- Removed the unneeded `System.ValueTuple` package reference (#100)
- The NuGet package now includes the readme and release notes

## 0.6.170

- Upgraded to SkiaSharp 4.153.1 (#118)
