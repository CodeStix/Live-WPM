# Live-WPM
A **Windows** overlay application to show your typing speed (words per minute) in realtime.

![screenshot](https://raw.githubusercontent.com/CodeStix/Live-WPM/master/screenshot.png)

## Using it

Everything is in the right-click menu (right-click the text):

| Menu item | What it does |
|---|---|
| **Move overlay** | Shows a frame around the overlay. Drag it anywhere, including to another monitor, then untick the item to make it click-through again. |
| **Theme** | Yellow text with no background (default), or a solid **Dark**, **Light** or **Terminal** box. |
| **Text size** | Small, Medium (default), Large or Extra large. |
| **Averaging period** | Over how long your speed is averaged: 5 seconds (default), 30 seconds, 1, 5 or 30 minutes. |
| **Count by** | **Characters / 5** (the standard WPM definition, default) or **Words** separated by spaces. |
| **Show WPM suffix** | Show `42 WPM` or just `42`. |
| **Enable smoothing** | Let the number glide instead of jumping. |
| **Exit** | Close the application. |

Everything above is remembered between runs (stored in `%APPDATA%\Live-WPM\settings.ini`).
If the saved position is on a monitor that is no longer connected, the overlay starts in the
top-left corner of the screen instead.

## How typing is counted

* Only keys that produce text count: letters, digits, punctuation, numpad keys, Space and Enter.
* **Shortcuts never count**: anything with Ctrl, Alt or the Windows key held (Ctrl+C, Alt+Tab, Win+E, ...),
  function keys, media keys, arrows and other navigation keys. AltGr characters such as `@` still count.
* Backspace and Delete **subtract**, so text you type and then delete does not count.
  Ctrl+Backspace subtracts the whole word it removes (the spaces before the cursor and the word before them).
* In **Characters / 5** mode, 5 characters make one word. In **Words** mode a word is counted when you finish it
  by typing a space or Enter after it, and deleting that space takes it back.
* The average covers the selected period, or the time since the app started if that is shorter.
  Time you spend not typing counts as zero, so pausing lowers the number.

The app only keeps counters and, so that Ctrl+Backspace knows how much it removed, whether each of the last
few typed characters was a space. It never stores or sends what you type. If the text before the cursor is
unknown (after moving with the arrow keys, or pasting), Ctrl+Backspace is assumed to remove an average word.

## Building

Open `Live-WPM.sln` in Visual Studio (.NET Framework 4.7.2) and build.
