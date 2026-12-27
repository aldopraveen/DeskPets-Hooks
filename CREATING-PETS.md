# Creating a pet

A pet is a folder with one `character.json` and one PNG per state. No code changes are needed.

    %USERPROFILE%\.deskpet\characters\my-cat\
        character.json
        idle.png
        working.png
        finished.png
        needs-input.png
        failed.png

Then right-click the tray icon and choose **Character → my-cat**. The folder name is the name in the menu. If something
is wrong with the files, the pet says what in its speech bubble.

## States

| State | When it plays | What it should say at a glance |
|---|---|---|
| `idle` (required) | After a finished chat until it is clicked, and between chats with "Show when idle" on | Calm, waiting |
| `working` | While the AI works, often for minutes | Busy, but easy to ignore |
| `finished` | The first 8 seconds after a reply finishes | Celebration |
| `needs-input` | Until it is clicked or answered | "Come here!" The most noticeable one |
| `failed` | Until it is clicked | Something went wrong |

A state you leave out plays `idle` instead.

## Sprite strips

Each PNG is one row of equal frames, left to right, with no gaps:

    +--------+--------+--------+--------+
    | frame0 | frame1 | frame2 | frame3 |     4 frames of 40 x 40 = a 160 x 40 PNG
    +--------+--------+--------+--------+

- **Same frame size in every state.** The number of frames may differ.
- **Transparent background.** Clicks pass through fully transparent pixels.
- **Feet on the bottom rows, body centred.** The pet is positioned by the bottom centre of the frame, so this stops it
  jumping sideways when the state changes.
- **Leave headroom.** Hats, raised arms, sparks and floating must fit inside the frame. The app adds its own bounce, speech
  bubble and badge (bottom right corner), so don't draw those.

### Frame size

| Style | Frame size | `pixelated` |
|---|---|---|
| Pixel art | **40 tall**, 40 to 64 wide | `true` |
| Smooth art | 160 to 320 tall, up to 512 | `false` |

Every pet is shown at about the same height, whatever its frame size. Pixel art is enlarged by whole numbers to stay
sharp, so heights other than 40 can come out noticeably bigger or smaller.

## character.json

    {
      "name": "My cat",
      "frameWidth": 48,
      "frameHeight": 40,
      "pixelated": true,
      "states": {
        "idle":        { "file": "idle.png",        "fps": 4 },
        "working":     { "file": "working.png",     "fps": 8 },
        "finished":    { "file": "finished.png",    "fps": 8 },
        "needs-input": { "file": "needs-input.png", "fps": 7 },
        "failed":      { "file": "failed.png",      "fps": 8, "loopFrom": 6 }
      }
    }

| Field | Meaning |
|---|---|
| `frameWidth`, `frameHeight` | 8 to 512 pixels |
| `fps` | 1 to 60. Use 4 to 6 for calm movement and 8 to 10 for lively movement |
| `loopFrom` | Optional. Plays the first frames once, then repeats from this frame, counting from 0. Good for a fall, then lying still |

## Design tips

- Make each state recognisable by its **outline** alone; the pet is small and seen from the corner of the eye.
- Add a dark one-pixel outline so it shows up on both light and dark wallpapers.
- Use 6 to 16 frames per state, and make the last one lead back into the first (or into `loopFrom`).
- Keep `working` gentle. Avoid flashing the whole picture in any state.
- Use a prop per state. The Grey Wizard has a floating pose, a cauldron, a raised staff, a "?" and a fall.
- Use artwork you made or are allowed to use, especially if you share the pet.

## Draw one with code

`tools/sprites.mjs` has small drawing helpers (needs Node.js 22.2 or later). Save this as `tools/draw-blob.mjs`:

```js
import { canvas, rect, round, outline, save } from './sprites.mjs';

const W = 48, H = 40;
function blob({ squash = 0, eyes = 2, color = '#7ed6a5', arm = 0 }) {
  const c = canvas(W, H);
  round(c, 12 - squash, 18 + squash, 24 + squash * 2, 20 - squash, color);
  if (arm) rect(c, 37, 24 - arm, 3, 8, color);
  outline(c, '#1f2440');
  rect(c, 18, 25 + squash, 3, eyes, '#1f2440'); rect(c, 27, 25 + squash, 3, eyes, '#1f2440');
  return c;
}

save('blob', 'Blob', {
  idle: { fps: 4, frames: [0, 0, 1, 1].map((squash) => blob({ squash })) },
  working: { fps: 8, frames: [0, 1, 2, 1].map((squash) => blob({ squash, color: '#7fb8ff' })) },
  'needs-input': { fps: 6, frames: [2, 6, 10, 6].map((arm) => blob({ arm, eyes: 4, color: '#ffd166' })) },
  failed: { fps: 4, frames: [0, 2, 4, 6, 6].map((squash) => blob({ squash, eyes: 1, color: '#b0b4c3' })), loopFrom: 3 },
}, process.argv[2]);
```

Run it with a file name to also get a preview sheet, one row per state:

```powershell
node tools/draw-blob.mjs preview.png
```

It writes to `src/DeskPet/characters/blob`. Copy that folder to `%USERPROFILE%\.deskpet\characters` to use it right away,
or run `install.ps1` to bundle it with the app. `tools/draw-pip.mjs` and `tools/draw-grey-wizard.mjs` are complete examples.

## Ask an AI agent to make one

> Read CREATING-PETS.md, tools/sprites.mjs and tools/draw-grey-wizard.mjs. Create a pet called **NAME** as
> `tools/draw-NAME.mjs`, using 48 x 40 frames.
> Idle: ... Working: ... Finished: ... Needs input: ... Failed: ...
> Render the preview sheet, look at it, and fix anything cut off, off-centre or hard to recognise. Then copy the pet to
> my characters folder.

## Before you share it

- [ ] `idle` exists and every strip's width divides evenly by `frameWidth`
- [ ] The feet stay in place when you switch states
- [ ] Nothing is cut off at the frame edges
- [ ] It is readable at size **Small** on a light and a dark background
- [ ] Every state looks right under **Test a reaction** in the tray menu
