# Live Scripture

Live Scripture listens to the sermon, writes down what the pastor says as they speak, and finds the
Bible verses they name or read out. A verse the pastor **names** goes on the projector by itself.
A verse they only **quote** waits for the operator. It works fully offline, on Windows 10 and 11.

## Get it free

- **[Get it from the Microsoft Store](https://apps.microsoft.com/detail/9NZQNPK9C0XS)**: the easiest way. Updates arrive by themselves.
- **[Download the setup](https://github.com/mrvutter/livescripture/releases/latest/download/LiveScripture-Setup.exe)** (789 MB):
  for computers without the Store, or to carry on a USB stick to a church without internet. Windows may say the publisher is
  unknown: choose **More info**, then **Run anyway**.

## Install the downloaded setup

Open **LiveScripture-Setup** and follow the usual steps: Next, Install, Finish. It has everything the app needs to
listen, so it works without internet and without an administrator password. It adds shortcuts to the Desktop and Start
menu. To remove it: Windows Settings, Apps, Live Scripture.

**Updates.** About once a day, when there is internet, the app looks whether a newer version is out. If so, an **Update**
button appears at the top; it never interrupts, and it will not close the app while you are listening or a verse is up. You
can also press **Check now** in Settings, under Updates, or switch the daily look off there. A setup run by hand says which version it found
and what it will become. Settings, Bibles and sermon notes stay. (The Microsoft Store updates its own version.)

## Why Windows may warn about it, and how that goes away

Windows shows "Windows protected your PC" for any program that has no publisher signature, and for new signed ones until
enough people have installed them. It is not a virus warning: Windows' own virus scan finds nothing in these files.
Apps installed from the **Microsoft Store** never get that warning, because Microsoft checks and signs them itself.
`setup\BuildStorePackage.ps1` makes the Store package (`dist\*.msix`); fill in the three values from Partner Center first.

## What you need

- A 64-bit Windows 10 or 11 computer with about 1.2 GB free.

- **Bibles.** The King James Version comes with the app (public domain). Other versions are not part of this project:
  each church adds the ones it is licensed to use, from the Bible files of its presentation software already on the
  computer or with **Add Bibles** in Settings. The app keeps its own copy on that computer and never sends it anywhere.
  It knows AMP, AMPC, GNT, KJV, MSG, NIV, NKJV and NLT. Check that your licence covers showing them this way.
- A microphone. A feed from the sound desk is much better than a laptop's own microphone. Microphones and sound cards can be
  plugged in or pulled out while the app is open: new ones appear in the list, and if the one in use is pulled out, the app moves to
  the computer's normal microphone until it is back.

## On Sunday

1. Open the app. A small loading window gets the voice model ready first (a few seconds; up to half a minute on a slower computer), so listening starts the moment you press the button. The Bibles then load by themselves in a few seconds.
2. Pick the microphone and press **Start listening**.
3. From left to right:
   - **Transcript:** the pastor's words, grey while still being heard and white once final.
   - **Found / History:** verses named or read, newest on top, and what has been shown.
   - **Find:** type `jn 3 16` to go to the chapter, or words from a verse to list every verse that has them
     (the exact phrase first, the words marked), each with **Open chapter**. Click = preview, double-click = show.
   - **Book, chapter, verse:** type in the three boxes, `gen` Tab `10` Tab `32`, and the preview follows as you type.
     Enter confirms, Enter again shows it. Space works like Tab; the lists still open with a click.
     As you type a book, the books that match are listed under the box (Up and Down to pick, or click one).
     A book, chapter or verse that does not exist cannot be typed; the note under the boxes says why.
   - **Preview and Live**, then **SHOW**, **HIDE** and the arrows for the previous and next verse.
4. **Auto-live** puts a named verse straight on the screen. Switch it off to approve every verse yourself.
5. **Reading a passage.** "Matthew 2 verse 1 to 16" opens at verse 1. The next verse goes up when someone says **"next verse"** or
   its number (**"verse two"**, or straight to **"verse eleven"**), or when you press Down. While a verse is only being read, the
   screen stays where it is.
6. **The first time** you open the app it offers to show you around (seven short stops). See it again with **Show me around** in
   Settings, under Help. Short tips appear under the transcript while listening, until you have read them or turned them off.

**Keys:** Down / Page Down = next verse, Up / Page Up = previous verse, Enter = show, Esc = hide, Ctrl+F = find.
In a list of Find results, Up and Down move through the results (the preview only, never the screen).

**Appearance:** Settings, Appearance: Dark, Light or Match Windows, for the operator's window. The projected verse keeps its own look.

## What it understands

| The pastor says | It finds |
| --- | --- |
| "John chapter three verse sixteen", "John 316" | John 3:16 |
| "first Corinthians thirteen four through seven" | 1 Corinthians 13:4-7 |
| "the book of Romans" … "chapter eight verse twenty-eight" | Romans 8:28 |
| *(after Romans 8:28)* "drop down to verse thirty-one" | Romans 8:31 |
| *(with Romans 8:31 on the screen)* "next verse", "previous verse" | Romans 8:32, Romans 8:30 |
| *(with Romans 8:31 on the screen)* "go back" (also "go back, go back a little" or "go back, let me read it again"), "go back two verses", "go back to 28" | Romans 8:30, Romans 8:29, Romans 8:28 |
| "NIV", "N I V", "New Living Translation", "Message translation", "Amplified version", "John 3:16 in the KJV" | that version, on the screen too; it stays until another is named or picked |
| "the message today", "share the good news", "God amplified it" | nothing: only "Message Bible", "read it in the Message", "give me the Amplified" and the like |
| reads a verse aloud without naming it | the verse, in the version whose wording is closest |
| "I had a job interview and Mark was there" | nothing: everyday words are not mistaken for books |

## Sermon notes

The whole sermon is kept in paragraphs, with the scriptures written out as references. **Copy for AI**, **Save as Word** or
**Save as text**. When you stop listening, a Word copy is also saved in `Documents\Live Scripture\Sermon Notes`.

## Screen look

Background picture with zoom and position, darkening, font, colours, outline, shadow, spacing, verse numbers, reference
position, and full screen or a band across the bottom. Words wrap and grow to fit the screen by themselves.

## Limits

- English only.
- A verse retold in the pastor's own words is usually not found.
- If the speech model mishears a number, the wrong verse can go up. Press Esc.
- On a computer without a separate graphics card, use the **Fastest** model. On such a computer the app reads speech on the
  processor and never on the built-in graphics chip (on Intel graphics the standard model crashed there in testing).

## Build

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download).
Needs [Inno Setup 6](https://jrsoftware.org/isinfo.php) too.

1. Make a folder named `Models` beside `BuildSetup.bat` and put in it a speech model (`.gguf`).
   Models are not in this project because of their size.
2. Run `BuildSetup.bat`. It makes `dist\LiveScripture-Setup.exe`, with the model and the texts in `licences` inside it.
   Those texts are for the model named in them; change them if you use another.

Settings › **Get the most accurate listening file** downloads Qwen3-ASR 1.7B (2.2 GB) into
`%LOCALAPPDATA%\LiveScripture\Models`, from one pinned version of the file, checked against its SHA-256 before use.

A `Models` folder kept beside the finished setup is installed too. That is how to add a larger, more accurate model for
computers with a strong graphics card.

`dotnet run -c Release --project src/LiveScripture.Check` runs the verse-finding checks against the Bibles on your computer.

## Credits

- Speech engine: transcribe.cpp, MIT licence (`THIRD-PARTY-transcribe.cpp-LICENSE.txt` and `src/LiveScripture/engine/licenses`)
- Speech model inside the setup: Licensed by NVIDIA Corporation under the NVIDIA Open Model License
- Most accurate speech model (downloaded on request): Qwen3-ASR by the Qwen team, Alibaba Cloud, Apache License 2.0
- Font: Geist, SIL Open Font License 1.1 (`src/LiveScripture/Fonts/OFL.txt`)
