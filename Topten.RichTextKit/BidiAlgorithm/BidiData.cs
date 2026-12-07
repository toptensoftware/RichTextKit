// RichTextKit
// Copyright © 2019-2020 Topten Software. All Rights Reserved.
// 
// Licensed under the Apache License, Version 2.0 (the "License"); you may 
// not use this product except in compliance with the License. You may obtain 
// a copy of the License at
// 
// http://www.apache.org/licenses/LICENSE-2.0
// 
// Unless required by applicable law or agreed to in writing, software 
// distributed under the License is distributed on an "AS IS" BASIS, WITHOUT 
// WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied. See the 
// License for the specific language governing permissions and limitations 
// under the License.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Topten.RichTextKit.Utils;

namespace Topten.RichTextKit
{
    /// <summary>
    /// Represents a unicode string and all associated attributes
    /// for each character required for the Bidi algorithm
    /// </summary>
    class BidiData
    {
        /// <summary>
        /// Construct a new empty BidiData
        /// </summary>
        public BidiData()
        {
            _types = new Buffer<Directionality>();
            _pairedBracketTypes= new Buffer<PairedBracketType>();
            _pairedBracketValues = new Buffer<int>();
        }

        List<int> _paragraphPositions = new List<int>();

        sbyte _paragraphEmbeddingLevel;
        public sbyte ParagraphEmbeddingLevel => _paragraphEmbeddingLevel;

        bool _hasBrackets;
        public bool HasBrackets => _hasBrackets;

        bool _hasX9Removals;

        /// <summary>
        /// True if the code points include any type that rule X9 removes: an embedding
        /// or override control, a PDF or a boundary neutral (such as a zero width joiner)
        /// </summary>
        public bool HasX9Removals => _hasX9Removals;

        bool _hasIsolates;
        public bool HasIsolates => _hasIsolates;

        /// <summary>
        /// Initialize with an array of Unicode code points
        /// </summary>
        /// <param name="codePoints">The unicode code points to be processed</param>
        /// <param name="paragraphEmbeddingLevel">The paragraph embedding level</param>
        public void Init(Slice<int> codePoints, sbyte paragraphEmbeddingLevel)
        {
            // Set working buffer sizes
            _types.Length = codePoints.Length;
            _pairedBracketTypes.Length = codePoints.Length;
            _pairedBracketValues.Length = codePoints.Length;

            _paragraphPositions.Clear();
            _paragraphEmbeddingLevel = paragraphEmbeddingLevel;
            _hasInsertedIsolates = false;

            // Resolve the directionality, paired bracket type and paired bracket values for
            // all code points
            _hasBrackets = false;
            _hasX9Removals = false;
            _hasIsolates = false;
            for (int i = 0; i < codePoints.Length; i++)
            {
                var bidiData = UnicodeClasses.BidiData(codePoints[i]);

                // Look up directionality
                var dir = (Directionality)(bidiData >> 24);
                _types[i] = dir;

                // Boundary neutrals count here too.  If Bidi isn't told about them it
                // leaves them in for the rules after X9, which gives them and the text
                // around them the wrong levels.
                if (Bidi.IsRemovedByX9(dir))
                    _hasX9Removals = true;

                switch (dir)
                {
                    case Directionality.LRI:
                    case Directionality.RLI:
                    case Directionality.FSI:
                    case Directionality.PDI:
                        _hasIsolates = true;
                        break;
                }

                // Lookup paired bracket types
                var pbt = (PairedBracketType)((bidiData >> 16) & 0xFF);
                _pairedBracketTypes[i]  = pbt;
                switch (pbt)
                {
                    case PairedBracketType.o:
                        _pairedBracketValues[i] = MapCanon((int)(bidiData & 0xFFFF));
                        _hasBrackets = true;
                        break;

                    case PairedBracketType.c:
                        _pairedBracketValues[i] = MapCanon(codePoints[i]);
                        _hasBrackets = true;
                        break;
                }

                /*
                if (_types[i] == RichTextKit.Directionality.B)
                {
                    _types[i] = (Directionality)Directionality.WS;
                    _paragraphPositions.Add(i);
                }
                */
            }

            // Create slices on work buffers
            Types = _types.AsSlice();
            PairedBracketTypes = _pairedBracketTypes.AsSlice();
            PairedBracketValues = _pairedBracketValues.AsSlice();
        }

        /// <summary>
        /// Map bracket types 0x3008 and 0x3009 to their canonical equivalents
        /// </summary>
        /// <param name="codePoint">The code point to be mapped</param>
        /// <returns>The mapped canonical code point, or the passed code point</returns>
        static int MapCanon(int codePoint)
        {
            if (codePoint == 0x3008)
                return 0x2329;
            if (codePoint == 0x3009)
                return 0x232A;
            else
                return codePoint;
        }

        Buffer<Directionality> _types;
        Buffer<PairedBracketType> _pairedBracketTypes;
        Buffer<int> _pairedBracketValues;

        /// <summary>
        /// The isolate level of a code point with no isolate control directly before it
        /// </summary>
        public const sbyte NoIsolate = sbyte.MaxValue;

        // The data with isolate controls inserted, and the index in it of each code point
        Buffer<Directionality> _isolatedTypes;
        Buffer<PairedBracketType> _isolatedPairedBracketTypes;
        Buffer<int> _isolatedPairedBracketValues;
        Buffer<int> _codePointPositions;
        bool _hasInsertedIsolates;

        /// <summary>
        /// Puts each text direction override in an isolate: an LRI or RLI before it and a
        /// PDI after it, which is how a browser treats &lt;span dir&gt;. Consecutive runs with
        /// the same direction share one isolate, and an override that holds a paragraph
        /// separator has one on each side of it. After this, the data holds the isolate
        /// controls as well as the code points.
        /// </summary>
        /// <param name="styleRuns">The style runs of the text, in order, covering all of it</param>
        public void InsertIsolates(IReadOnlyList<StyleRun> styleRuns)
        {
            // Every code point needs a style run, or it would get no level
            int covered = 0;
            for (int r = 0; r < styleRuns.Count; r++)
            {
                if (styleRuns[r].Start != covered)
                    throw new ArgumentException("Style runs must be contiguous", nameof(styleRuns));
                covered = styleRuns[r].End;
            }
            if (covered != _types.Length)
                throw new ArgumentException("Style runs must cover all the text", nameof(styleRuns));

            if (_isolatedTypes == null)
            {
                _isolatedTypes = new Buffer<Directionality>();
                _isolatedPairedBracketTypes = new Buffer<PairedBracketType>();
                _isolatedPairedBracketValues = new Buffer<int>();
                _codePointPositions = new Buffer<int>();
            }
            _isolatedTypes.Clear();
            _isolatedPairedBracketTypes.Clear();
            _isolatedPairedBracketValues.Clear();
            _codePointPositions.Clear();
            var positions = _codePointPositions.Add(_types.Length, false);

            // The direction of the open isolate, and the number of isolates the text has
            // opened inside it and not closed yet
            var open = TextDirection.Auto;
            int nestedIsolates = 0;
            var types = _types.AsSlice().AsSpan();
            for (int r = 0; r < styleRuns.Count; r++)
            {
                var styleRun = styleRuns[r];
                var direction = styleRun.Style.TextDirection;
                if (direction != open)
                    CloseIsolate();

                int i = styleRun.Start;
                while (i < styleRun.End)
                {
                    // Most code points are copied as they are, so copy them in one go up
                    // to the next one that needs more
                    int copyFrom = i;
                    while (i < styleRun.End && !NeedsHandling(types[i], direction, open))
                        i++;
                    CopyUnchanged(copyFrom, i - copyFrom, positions);
                    if (i == styleRun.End)
                        break;

                    var type = types[i];
                    if (type == Directionality.B)
                        CloseIsolate();
                    else if (direction != open)
                    {
                        Append(direction == TextDirection.LTR ? Directionality.LRI : Directionality.RLI, PairedBracketType.n, 0);
                        open = direction;
                    }

                    // Like the end of a <span dir> in a browser, the end of the override closes
                    // what the text opened inside it, and nothing inside it can close it
                    // early: a PDI with nothing to close does nothing, like a boundary neutral
                    // (BN), which is still a format code for rules X9 and L1
                    if (open != TextDirection.Auto)
                    {
                        if (type.IsIsolateInitiator())
                            nestedIsolates++;
                        else if (type == Directionality.PDI && nestedIsolates == 0)
                            type = Directionality.BN;
                        else if (type == Directionality.PDI)
                            nestedIsolates--;
                    }

                    positions[i] = _isolatedTypes.Length;
                    Append(type, _pairedBracketTypes[i], _pairedBracketValues[i]);
                    i++;
                }
            }
            CloseIsolate();

            Types = _isolatedTypes.AsSlice();
            PairedBracketTypes = _isolatedPairedBracketTypes.AsSlice();
            PairedBracketValues = _isolatedPairedBracketValues.AsSlice();
            _hasIsolates = true;
            _hasInsertedIsolates = true;

            void CloseIsolate()
            {
                if (open != TextDirection.Auto)
                {
                    for (int i = 0; i <= nestedIsolates; i++)
                        Append(Directionality.PDI, PairedBracketType.n, 0);
                }
                open = TextDirection.Auto;
                nestedIsolates = 0;
            }
        }

        /// <summary>
        /// Checks if a code point can't just be copied by InsertIsolates: a paragraph
        /// separator closes the isolate, the first code point of an override opens it, and
        /// isolate controls inside one are counted so that its end can close them
        /// </summary>
        static bool NeedsHandling(Directionality type, TextDirection direction, TextDirection open)
        {
            if (type == Directionality.B)
                return true;
            if (direction == TextDirection.Auto)
                return false;
            return direction != open || type.IsIsolateInitiator() || type == Directionality.PDI;
        }

        /// <summary>
        /// Copies a range of the code points' data, unchanged, to the end of the data with
        /// isolates, and records where each code point went
        /// </summary>
        void CopyUnchanged(int start, int length, Slice<int> positions)
        {
            if (length == 0)
                return;

            int position = _isolatedTypes.Length;
            _isolatedTypes.Add(_types.SubSlice(start, length));
            _isolatedPairedBracketTypes.Add(_pairedBracketTypes.SubSlice(start, length));
            _isolatedPairedBracketValues.Add(_pairedBracketValues.SubSlice(start, length));

            var codePointPositions = positions.SubSlice(start, length).AsSpan();
            for (int i = 0; i < codePointPositions.Length; i++)
                codePointPositions[i] = position + i;
        }

        void Append(Directionality type, PairedBracketType pairedBracketType, int pairedBracketValue)
        {
            _isolatedTypes.Add(1, false)[0] = type;
            _isolatedPairedBracketTypes.Add(1, false)[0] = pairedBracketType;
            _isolatedPairedBracketValues.Add(1, false)[0] = pairedBracketValue;
        }

        /// <summary>
        /// Gets the level of each code point from the levels resolved for the data, which
        /// holds the isolate controls inserted by <see cref="InsertIsolates"/> as well
        /// </summary>
        /// <param name="dataLevels">The resolved level of each entry in the data</param>
        /// <param name="levels">Receives the level of each code point</param>
        /// <param name="isolateLevels">Receives, for each code point, the lowest level of the
        /// inserted isolate controls directly before it, or <see cref="NoIsolate"/>. Line
        /// layout needs them: rule L2 doesn't reverse text on either side of a control at a
        /// lower level as one sequence.</param>
        public void GetCodePointLevels(Slice<sbyte> dataLevels, Slice<sbyte> levels, Slice<sbyte> isolateLevels)
        {
            if (!_hasInsertedIsolates)
                throw new InvalidOperationException("InsertIsolates must be called first");
            if (dataLevels.Length != Types.Length)
                throw new ArgumentException("There must be a level for each entry in the data", nameof(dataLevels));
            if (levels.Length != _codePointPositions.Length || isolateLevels.Length != _codePointPositions.Length)
                throw new ArgumentException("There must be a level for each code point", nameof(levels));

            int previous = -1;
            for (int i = 0; i < levels.Length; i++)
            {
                int position = _codePointPositions[i];
                sbyte isolateLevel = NoIsolate;
                for (int j = previous + 1; j < position; j++)
                    isolateLevel = Math.Min(isolateLevel, dataLevels[j]);

                levels[i] = dataLevels[position];
                isolateLevels[i] = isolateLevel;
                previous = position;
            }
        }

        /// <summary>
        /// The directionality of each code point (and of each isolate control inserted by
        /// <see cref="InsertIsolates"/>)
        /// </summary>
        public Slice<Directionality> Types;

        /// <summary>
        /// The paired bracket type for each code point
        /// </summary>
        public Slice<PairedBracketType> PairedBracketTypes;

        /// <summary>
        /// The paired bracket value for code code point
        /// </summary>
        /// <remarks>
        /// The paired bracket values are the code points
        /// of each character where the opening code point
        /// is replaced with the closing code point for easier
        /// matching.  Also, bracket code points are mapped
        /// to their canonical equivalents
        /// </remarks>
        public Slice<int> PairedBracketValues;

        public Buffer<sbyte> _tempLevelBuffer;

        /// <summary>
        /// Gets a temporary level buffer.  Used by TextBlock for the
        /// levels of the data, before they are mapped to the code points.
        /// </summary>
        /// <param name="length">Length of the required buffer</param>
        /// <returns>An uninitialized level buffer</returns>
        public Slice<sbyte> GetTempLevelBuffer(int length)
        {
            if (_tempLevelBuffer == null)
                _tempLevelBuffer = new Buffer<sbyte>();

            _tempLevelBuffer.Clear();
            return _tempLevelBuffer.Add(length, false);
        }
    }
}
