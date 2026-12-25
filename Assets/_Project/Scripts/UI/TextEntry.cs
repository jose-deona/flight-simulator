using System;

namespace FlightSimulator.UI
{
    /// <summary>
    /// A short text being written place by place: the code of a game or the player's nickname. It can be
    /// typed, pasted, or chosen with a controller, going through the letters of each place. Only the
    /// letters it is given get in. It knows nothing about the screen, so it can be checked on its own.
    /// </summary>
    public sealed class TextEntry
    {
        /// <summary>A place nothing has been written in yet.</summary>
        public const char Empty = '_';

        private readonly string letters;
        private readonly bool whole;
        private readonly char[] places;

        /// <param name="length">Places there are to write in.</param>
        /// <param name="letters">What can be written, in capitals and in the order the controller goes through it.</param>
        /// <param name="whole">True when every place has to be filled, as in a code. Otherwise a space leaves a place empty.</param>
        public TextEntry(int length, string letters, bool whole)
        {
            this.letters = letters;
            this.whole = whole;
            places = new char[length];
            Clear();
        }

        public int Length => places.Length;

        /// <summary>The place the next letter goes to, from 0.</summary>
        public int Cursor { get; private set; }

        /// <summary>True when there is nothing left to write.</summary>
        public bool IsComplete => !whole || Array.IndexOf(places, Empty) < 0;

        /// <summary>What has been written, with a space in the empty places between letters.</summary>
        public string Text => new string(places).Replace(Empty, ' ').Trim();

        /// <summary>The letter in a place.</summary>
        public char this[int place] => places[place];

        public void Clear()
        {
            Array.Fill(places, Empty);
            Cursor = 0;
        }

        /// <summary>Writes a letter and goes on to the next place. Anything that cannot be written is ignored.</summary>
        public void Type(char letter)
        {
            letter = char.ToUpperInvariant(letter);
            if (letter == ' ' && !whole)
            {
                letter = Empty;
            }
            else if (letters.IndexOf(letter) < 0)
            {
                return;
            }

            places[Cursor] = letter;
            Move(1);
        }

        /// <summary>
        /// Writes a text from the first place, leaving out what cannot be written. Nothing changes when
        /// nothing of it can, or when every place has to be filled and it does not have that many letters.
        /// </summary>
        public void Paste(string text)
        {
            char[] allowed = Array.FindAll((text ?? "").ToUpperInvariant().ToCharArray(), letter => letters.IndexOf(letter) >= 0 || (letter == ' ' && !whole));
            if (allowed.Length == 0 || (whole && allowed.Length != Length))
            {
                return;
            }

            Clear();
            for (int i = 0; i < Math.Min(allowed.Length, Length); i++)
            {
                Type(allowed[i]);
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
            int now = letters.IndexOf(places[Cursor]);
            int next = now >= 0 ? now + step : step > 0 ? 0 : letters.Length - 1;
            places[Cursor] = letters[(next + letters.Length) % letters.Length];
        }
    }
}
