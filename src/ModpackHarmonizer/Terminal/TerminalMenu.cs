using System;
using System.Collections.Generic;
using System.Linq;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Application;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace ModpackHarmonizer
{
    /// <summary>What every menu of this mod at the ship's terminal draws with: a boxed page of text over a list of lines.</summary>
    internal abstract class TerminalMenu : InteractiveTerminalApplication<CursorElement>
    {
        /// <summary>Lines on one page of a long list, before "More" and "Earlier".</summary>
        protected const int PerPage = 8;

        protected static CursorElement Item(string name, Action action) => CursorElement.Create(name, "", action);

        /// <summary>Closes the terminal menu.</summary>
        protected static CursorElement Leave() => Item("Leave", () => UnityEngine.Object.Destroy(InteractiveTerminalManager.Instance.gameObject));

        protected void Show(string title, ITextElement text, List<CursorElement> lines)
        {
            var menu = CursorMenu<CursorElement>.Create(0, '>', lines.ToArray());
            SwitchScreen(BoxedScreen.Create(title, new[] { text, TextElement.Create(" "), menu }), menu, false);
        }

        protected void Show(string title, string text, List<CursorElement> lines) => Show(title, TextElement.Create(text), lines);

        /// <summary>One page of a list, with the lines for the other pages.</summary>
        protected static List<CursorElement> Page(List<CursorElement> all, int page, Action<int> show)
        {
            var lines = all.Skip(page * PerPage).Take(PerPage).ToList();
            if ((page + 1) * PerPage < all.Count) lines.Add(Item("More", () => show(page + 1)));
            if (page > 0) lines.Add(Item("Earlier", () => show(page - 1)));
            return lines;
        }
    }
}
