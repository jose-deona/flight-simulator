using System;
using System.Text;

namespace FlightSimulator.UI
{
    /// <summary>
    /// A game code being written, letter by letter. It can be typed, pasted, or chosen with a controller,
    /// going through the letters of each place. Only the letters and digits a code can have get in.
    /// It knows nothing about the screen, so it can be checked on its own.
    /// </summary>
    public sealed class CodeEntry
    {
        /// <summary>Letters and digits in a code.</summary>
        public const int Length = 6;

        /// <summary>A place nothing has been written in yet.</summary>
        public const char Empty = '_';

        private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        private readonly char[] places = new char[Length];

        public CodeEntry()
        {
            Clear();
        }

        /// <summary>The place the next letter goes to, from 0.</summary>
        public int Cursor { get; private set; }

        /// <summary>True when every place has a letter.</summary>
        public bool IsComplete => Array.IndexOf(places, Empty) < 0;

        /// <summary>The code, with <see cref="Empty"/> in the places without a letter.</summary>
        public string Text => new string(places);

        /// <summary>The letter in a place.</summary>
        public char this[int place] => places[place];

        public void Clear()
        {
            Array.Fill(places, Empty);
            Cursor = 0;
        }

        /// <summary>Writes a letter and goes on to the next place. Anything a code cannot have is ignored.</summary>
        public void Type(char letter)
        {
            letter = char.ToUpperInvariant(letter);
            if (Letters.IndexOf(letter) < 0)
            {
                return;
            }

            places[Cursor] = letter;
            Move(1);
        }

        /// <summary>Writes a whole code from the first place, skipping spaces and the like. Nothing changes when there is no code in the text.</summary>
        public void Paste(string text)
        {
            var code = new StringBuilder();
            foreach (char letter in text ?? "")
            {
                if (Letters.IndexOf(char.ToUpperInvariant(letter)) >= 0)
                {
                    code.Append(letter);
                }
            }

            if (code.Length != Length)
            {
                return;
            }

            Clear();
            for (int i = 0; i < Length; i++)
            {
                Type(code[i]);
            }
        }

        /// <summary>Rubs out the letter in this place or, when it is empty, the one before.</summary>
        public void Erase()
        {
            if (places[Cursor] == Empty)
            {
                Move(-1);
            }

            places[Cursor] = Empty;
        }

        /// <summary>Goes to another place, stopping at the ends.</summary>
        public void Move(int step)
        {
            Cursor = Math.Clamp(Cursor + step, 0, Length - 1);
        }

        /// <summary>Changes the letter in this place for the next or the previous one, going round at the ends.</summary>
        public void Change(int step)
        {
            int now = Letters.IndexOf(places[Cursor]);
            int next = now >= 0 ? now + step : step > 0 ? 0 : Letters.Length - 1;
            places[Cursor] = Letters[(next + Letters.Length) % Letters.Length];
        }
    }
}
