using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// What the menu's pages share while one of them is up: the tab that is selected, how far its list is scrolled,
    /// and the line the page says after an action (why it was refused, what it did). The app starts it over when
    /// the page or the tab changes; the pages read and write it here instead of in each other's fields.
    /// </summary>
    internal sealed class MenuState
    {
        /// <summary>The selected tab: an index into the page's row of tabs.</summary>
        public int Tab { get; private set; }

        /// <summary>How far the page's list is scrolled.</summary>
        public Vector2 Scroll;

        /// <summary>What the page has to say after an action; empty when it has nothing to say.</summary>
        public string Notice = "";

        /// <summary>A page or a tab was opened: its list starts at the top, with nothing said.</summary>
        public void Open(int tab)
        {
            Tab = tab;
            Scroll = Vector2.zero;
            Notice = "";
        }
    }

    /// <summary>
    /// A page of the menu that is drawn on the sheet. It says what its ribbon reads and which folder tabs stand on
    /// the sheet (none for a page without tabs), and draws what is inside; the app only picks the page.
    /// </summary>
    internal interface ISheetPage
    {
        string Title { get; }
        string[] Tabs { get; }
        void Draw(float x, float y, float width, float height);
    }
}
