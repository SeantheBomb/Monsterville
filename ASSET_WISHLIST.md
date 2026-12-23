# Art wishlist for Odette

Ordered by how much each one improves the game. Everything here has a placeholder that works today, so nothing is blocked. Character files dropped into `Assets/_Art/Characters/Animation/` as `.aseprite` are picked up automatically (that covers sections 1 and 2, except Amethyst's second attack). Effect files in sections 3 to 8 need a small bit of code on my side to hook in, so just send them and I'll wire them up.

## House rules for every file
- **Scale:** 32 pixels = 1 game unit. Characters stay about 32 px wide, 64 px tall (Amethyst 32x32).
- **Canvas:** keep the canvas the same size on every frame of a character. The feet sit at the bottom edge, which is the pivot.
- **Facing:** characters face RIGHT. The game flips them.
- **Tags:** name animation tags exactly `Idle`, `Run`, `Jump`, `Hurt`, `Punch`, `Block`. Set frame durations in Aseprite, the game uses them.
- **Effects:** a transparent background, one tag or none, frame time in Aseprite.

## 1. Hurt, Punch and Block for every character (biggest win)
Today only Idle, Run and Jump exist for Steven, Pearl, Garnet and Amethyst, so attacks and hits show no body movement.

| Character | Hurt | Punch (attack) | Block |
|---|---|---|---|
| Steven | 2 frames, 0.1s each (flinch back) | 3 frames: wind-up 0.1s, strike 0.1s, recover 0.15s | 1-2 frames held (shield bubble pose) |
| Pearl | 2 frames | 3 frames, a quick spear jab, total about 0.35s | 1-2 frames, spear across her body |
| Garnet | 2 frames | 3-4 frames, heavy gauntlet punch, total about 0.7s | 1-2 frames, arms crossed |
| Amethyst | 2 frames | **two attacks**: a punch (about 0.35s) and a kick (about 0.55s), in one file with tags `Punch` and `Punch2` | 1-2 frames |

Canvas stays the same as the character's Idle file. The attack timings in the game are about the lengths above, so draw the "hit" frame at the strike moment.

## 2. Centipede animations
Currently a single still frame. 32x32 canvas, faces right.
- `Idle`: 2 frames (twitching feelers)
- `Run`: 4 frames, 0.1s each (scuttle)
- `Punch` (the bite): 3 frames: rear back 0.2s, lunge 0.1s, recover 0.2s
- `Hurt`: 2 frames

## 3. Weapon swing frames (3 small files, replaces what the code animates now)
The game currently slides and rotates your static weapon sprites. Hand-drawn swings would look much better. 48x32 canvas, hilt or hand at the left middle, 3-5 frames at 0.04s each.
- Pearl: spear/sword thrust with a thin speed line
- Garnet: gauntlet punch with a shockwave ring at the end
- Amethyst: whip crack with a curve trailing behind

## 4. Hit and block impact effects
Replaces the generated sparks. 32x32 canvas, centered, 4 frames at 0.04s each.
- `Hit`: a star-shaped comic burst (white and yellow)
- `Block`: a bubble or shield ring with a ripple (blue-white)
- `HitHeavy`: bigger version of Hit, 5 frames, for Garnet's punch

## 5. Enemy spawn effect
Marks the two edges where waves walk in, so players learn where enemies come from. 32x16 canvas, 6 frames at 0.08s each, played on the floor: a crack, hole or purple rift opening, ending with it still open for one frame.

## 6. Wave progress art
For the bar across the top of the screen.
- Centipede head icon, 16x16, 1 frame, to sit at the end of the bar
- Bar frame, 200x16, with 9-slice friendly ends (transparent middle)
- A "wave coming" banner, 160x32, with a warning symbol (optional, the text version works)

## 7. Heal and pickup effect
Used when the party heals between waves. 16x16, 5 frames at 0.06s each, a green plus sign that rises and fades.

## 8. Polish, lower priority
- Garnet, Pearl and Amethyst `Victory` pose, 4 frames, for when the encounter finishes
- Steven `Block` bubble as a separate effect, 32x32, 4-frame loop
- Floor dust puff for landing and running, 16x16, 4 frames
- Death pose for the Gems (they currently just vanish and respawn), 3 frames each

## 9. Boss fight (level 1, mama centipede)
The boss is built from your four sprites (head, mane, body segment, tail) and currently works. These would make it feel finished. Everything is 32 px = 1 unit and the pieces face LEFT.
- **Head animation**, 32x32, 4 frames at 0.1s: `Idle` (mouth twitching), `Spit` (mouth opens wide, 3 frames, drawn as it fires acid), `Stunned` (eyes spiralling, 2 frames), `Hurt` (1 frame). Needs a tag per animation.
- **Body segment**, 32x32, 4 frames at 0.08s, a walking loop for the little legs (they currently just squash and stretch), plus a **stunned** version with the legs curled up, 1 frame.
- **Acid blob**, 16x16, 3 frames at 0.08s (wobbling), plus a **splat** effect, 24x24, 4 frames at 0.06s, for when it hits something. Currently a green circle.
- **Telegraph effect** for the head before an attack, 32x32, 4 frames: a green glow gathering at the mouth.
- **Stun stars** that circle its head, 16x16 star, 2 frames. Currently generated stars.
- **Cover pillar**, 48x96, temple-style (a crystal pillar or the temple door pillar), plus a separate **roof** piece, 112x16. Currently flat pink blocks.
- **Platform** art, 112x16 and 80x16, matching the temple (a bench, shelf or crates). Currently flat cream bars.
- **Frozen freezer**: the freezer hitting the boss, a quick cold flash, 48x48, 4 frames.
- **Victory pose** for the three Gems (listed in section 8), because this is where it plays.
- **Game over screen** ("You died" + Replay), optional: a sad Steven portrait, 96x96, 2 frames, to sit above the words. Currently it is a plum screen with a pink star.
- **Poof and gem art** (the four gem sprites are in and used). Still wanted: a **bubble** for the end of the boss fight, 64x64, 4-frame wobble loop plus a 3-frame "pop in" (it is a plain pink circle now), and a small **sparkle** that rises off a poofed gem, 8x8, 4 frames. The Gems' own poof reuses the DeathPoof effect.
- **Smash effect** for the freezer hitting a centipede baby, 32x32, 4 frames (it shows "SMASH!" text for now).
- **Freezer marker**, a bobbing arrow, 16x24, 2 frames, for when the freezer has been dropped during the boss fight (a yellow star for now).
- **Cutscene art.** Lars (idle plus a talking pose, he is a plain orange stand-in right now), a Big Donut interior background (a flat peach room for now), and Steven poses for eating a cookie cat and cheering. Odette's Gems and Steven already work as cutscene actors; extra poses (Garnet and Pearl surprised, Amethyst laughing) would help.

