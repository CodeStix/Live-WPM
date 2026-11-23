# Live-WPM
A **Windows** overlay application to show your typing speed (words per minute) in realtime.

![screenshot](https://raw.githubusercontent.com/CodeStix/Live-WPM/master/screenshot.png)

## Using it

Everything is in the right-click menu (right-click the yellow text):

| Menu item | What it does |
|---|---|
| **Move overlay** | Shows a grey box around the text. Drag the box anywhere, including to another monitor, then untick the item to make it click-through again. |
| **Averaging period** | Choose over how long your speed is averaged: 5 seconds (default), 30 seconds, 1, 5 or 30 minutes. |
| **Show WPM suffix** | Show `42 WPM` or just `42`. |
| **Enable smoothing** | Let the number glide instead of jumping. |
| **Exit** | Close the application. |

Your position, averaging period and the two checkboxes are remembered between runs
(stored in `%APPDATA%\Live-WPM\settings.ini`). If the saved position is on a monitor that is
no longer connected, the overlay starts in the top-left corner of the screen instead.

## How words are counted

* One word is 5 typed characters.
* Backspace and Delete **subtract** a character, so text you type and then delete does not count.
  Ctrl+Backspace subtracts the whole word it removes.
* Shortcuts (Ctrl+C, Ctrl+V, ...), modifier keys, arrows and other keys that do not produce text are ignored.
* The average covers the selected period, or the time since the app started if that is shorter.
  Time you spend not typing counts as zero, so pausing lowers the number.

The app only keeps counters and, for Ctrl+Backspace, whether the last few typed characters were spaces.
It never stores or sends what you type.

## Building

Open `Live-WPM.sln` in Visual Studio (.NET Framework 4.7.2) and build.
