# Don’t Mess With Big Foot: game design document

Last updated: January 1, 2027

## Overview

1 to 6 friends play photographers who have one day to prove Bigfoot exists. Bigfoot is faster, stronger, and armed with a yogurt machine. The photographers can’t fight back: they can only sneak, distract him, run, and take one more photo than they should.

|  |  |
| --- | --- |
| Genre | Online co-op action comedy, first person |
| Players | 1 to 6 photographers against an AI Bigfoot; best with 4 to 6 |
| Match length | 10 to 15 minutes, one full day from 6 a.m. to 3 a.m. |
| Setting | A bright, colorful forest with a day-night cycle, in a pre-digital era |
| Engine | Unity 6.7 LTS with URP |
| Languages | English and Spanish |

Four ideas decide every design argument:

- **One more photo.** Greed is the engine. The best shots are the most dangerous ones, and a photo is worth nothing until it reaches the van.
- **Scared, then laughing.** Bigfoot is a real threat, but every defeat is a joke. Nobody dies; they get covered in yogurt.
- **Bigfoot has a life.** He waters plants, watches TV, and pets his dog. Catching him being ordinary is the prize.
- **Everything is physical.** Photos are paper in your hand, damage is cracks on the camera. The clock and the proof meter are strips of paper on the screen.

Numbers and details marked *proposed* are first guesses to tune in playtests.

## Player goals

Each goal feeds the next: a good shot fills the proof meter, a won match fills albums, full albums unlock cameras and cosmetics, and achievements unlock new characters.

| Horizon | Goal | What the player is thinking |
| --- | --- | --- |
| Short: seconds | Get the shot, escape, pick up dropped photos, save a teammate | “He’s petting the dog. If I crawl a little closer…” |
| Medium: one match | Fill the proof meter before 3 a.m. and take the best photo of the group | “We need one more great photo, and I have two shots left.” |
| Long: many sessions | Complete every album, unlock every character, camera and outfit, beat the hardest level, cover the studio walls | “I still need him dancing to finish this album.” |

## Match flow

A match is one trip to the forest, from the studio to the front page of the newspaper.

1. **Studio.** The group meets in a cabin by the road, a little away from the forest. Players look at albums and the best photos on the walls, choose a level, and decide who they are and what they wear.
2. **Packing.** Everyone chooses one of the cameras they have unlocked, and three distractions, and sees what the others bring. The van leaves when everyone is ready, or when the host doesn't want to wait.
3. **Van.** Everyone gets in and arrives at the edge of the forest at 6 a.m.
4. **Hunt.** Players find Bigfoot, photograph him, and escape.
5. **Bank.** Photos count only when delivered to the van, which also refills film.
6. **Finale.** When the proof meter fills, Bigfoot goes berserk with his giant yogurt, and at least one player must escape in the van.
7. **Newspaper.** The front page shows the result, and the group returns to the studio.

### The day

At a 12-minute match (*proposed*), one in-game hour lasts about 34 seconds.

| Phase | In-game time | Real time | What changes |
| --- | --- | --- | --- |
| Morning | 6 a.m. to noon | about 3.5 min | Scouting. Bigfoot is relaxed. He has only plain yogurt until 9 a.m., when his first sticky ones are ready. |
| Afternoon | Noon to 7 p.m. | 4 min | The hunt. Low sun causes lens flare, and explosive yogurt unlocks at 5 p.m. |
| Night | 7 p.m. to 3 a.m. | about 4.5 min | Chaos. Photos need the flash, which gives you away. |

### Winning and losing

- **Photographers win** by filling the proof meter and getting at least one player away in the van.
- **Bigfoot wins** at 3 a.m. if the meter isn’t full. If it is full, the van can still leave after 3 a.m.
- **Bigfoot also wins** if every camera is broken, no repairs remain, and no photos are left to bank. For now repairs have no limit, so this can't happen.

Photographers win or lose together, but the newspaper ranks who took the best photo, so there is always a little rivalry. Bigfoot should win slightly more often: aim for photographers winning about 40% of matches (*proposed*).

### The finale

One survivor is enough. A player must reach the van and hold out for the 27 seconds it takes to start, while its noise draws Bigfoot and his giant yogurt. If a yogurt hits the van, it stalls: somebody has to start it again, and it goes on from where it was (*proposed*).

When the van leaves, everyone wins, including players left behind. Those players only lose the photos in their hands, so there is still a good reason to get aboard.

## Photographers

A photographer carries a camera in one hand and printed photos in the other. They have no weapons and are always slower than Bigfoot.

### Controls

Keyboard and gamepad are both supported from the first build. The gamepad column is *proposed*.

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Move and look | WASD, mouse | Sticks |
| Sprint | Shift | Press left stick |
| Crouch | Ctrl | B |
| Jump | Space | A |
| Raise camera | Hold right click | Hold LT |
| Take photo | Left click, camera raised | RT, camera raised |
| Zoom | Mouse wheel, camera raised | LB / RB, camera raised |
| Flash on or off | F | Y |
| Interact, pick up, bank | E | X |
| Choose distraction | 1 to 3 | LB / RB, camera lowered |
| Throw distraction | Left click, camera lowered | RT, camera lowered |
| Look at photos | Hold Tab | Hold D-pad up |
| Drop or swap a photo | While looking at photos: mouse wheel to choose, left click to drop | While looking at photos: LB / RB to choose, RT to drop |
| Wipe the lens | R | D-pad down |

These are the buttons a new player finds. Each one can be changed in the settings, separately for keyboard and mouse and for the gamepad. If the new button already did something, the two actions swap. The sticks, and Escape and Start for the menu, never change.

### Taking a photo

- Players walk with the camera in hand. Holding right click raises it to the eye, and the whole view becomes the viewfinder.
- The photo is captured at the exact moment of the click. The lens then closes and reopens for 1 second before it can shoot again.
- The score appears immediately, with every bonus and penalty listed.
- Players can sprint with the camera raised, with heavy shake and blur.
- The shutter is audible by day, and the flash is visible at night. Every photo risks giving you away.

### Film and photos

Film limits how many attempts you get. Your hand limits how many photos you keep.

- Each camera holds 6 to 10 shots, refilled only at the van.
- A photographer can carry three photos, fanned out in the free hand and visible to everyone.
- Every photo shows 1 to 5 stars on its front, with the exact points in smaller print, so its value is clear at a glance.
- With a full hand, the newest photo replaces the worst one by default. The extra photo falls to the ground.
- A photo dropped on purpose flies a step ahead like a playing card, face up and spinning, so whoever threw it sees where it lands.
- Players can choose a different photo to drop at any time, or swap one for a photo on the ground. On the walk back to the van, a lucky encounter can still improve the set.
- A stun scatters all carried photos. Anyone can pick them up and bank them, if they get there before Bigfoot stomps on them.

### Getting hit

- The view switches to third person so you see your floppy body fly, then returns to first person when you stand up.
- Yogurt stays on the lens until you wipe it, and ends up in the photos you take until then.
- Each hit damages the camera, shown as cracks. The third one breaks it, or the fourth one in a group of 1 or 2 (*proposed*), and then it can’t take photos. Whoever aims with a broken camera reads in the middle of the viewfinder that the van can repair it, or that it no longer can.
- A player with a broken camera can still carry photos and distract Bigfoot. The van repairs cameras slowly, for now as many times as needed.
- After standing up, players can’t be stunned again for 3 seconds (*proposed*), so nobody gets stuck on the floor.

### Escaping

Nobody outruns Bigfoot. Players break line of sight, hide in bushes, lure him into a pit, or throw a distraction. Selecting a distraction tucks the photos away.

| Distraction | Effect (*proposed*) |
| --- | --- |
| Squeaky toy | Noise pulls him, and his dog, to where it lands |
| Banana | He slips if he steps on it, and so do your friends. A small glint shows it to them, and his feet are so big that he hardly misses it |
| Cardboard Bigfoot | He stops to admire or argue with it |
| Dog treat | Befriends the dog so it stops barking at you |

Each player packs three of them before the match, one use each. All of them are available from the start, and the same one can be packed more than once (*proposed*), so a group can agree on a plan.

Players can also sneak into the cabin and turn on his TV, which draws him back to the couch.

## Photo scoring

One great photo is worth more than dozens of panicked ones, so waiting for the right moment is always a real gamble. Bigfoot’s activity sets the base points, and everything about the shot multiplies them.

```math
\text{Proof points} = \text{activity} \times \text{visibility} \times \text{framing} \times \text{closeness} \times \text{danger} \times \text{stability} \times \text{conditions} \times \text{repeat}
```

All values below are *proposed*.

### Activity points

| What Bigfoot is doing | Points |
| --- | --- |
| Walking or standing | 100 |
| Running or chasing you | 150 |
| Celebrating a hit | 150 |
| Gathering ingredients | 200 |
| Stuck in a pit | 250 |
| Watering plants | 300 |
| Washing his feet or skipping stones at the lake (*proposed*) | 300 |
| Watching TV | 350 |
| Making yogurt | 400 |
| Petting his dog | 450 |
| Sleeping or dancing (rare) | 500 |

### Multipliers

| Aspect | On-screen label | Multiplier |
| --- | --- | --- |
| Centered, with at least 80% of his body visible | BULLSEYE! | ×1.5 |
| Placed on the rule-of-thirds grid | RULE OF THIRDS! | ×1.5 |
| Fills a good part of the frame | CLOSE-UP! | up to ×2 |
| Taken near him, whatever the zoom | DANGER ZONE! | up to ×1.5 |
| Taken while crouching | STEADY HANDS! | ×1.25 |
| Only part of his body visible | CUT OFF | ×0.5 |
| Only a hand or a foot visible | IS THAT A FOOT? | ×0.1 |
| Taken while jumping | SHAKY | ×0.5 |
| Taken while sprinting | BLURRY | ×0.4 |
| Taken with yogurt on the lens, which also covers part of the photo | YOGURT! | ×0.5 |
| Sun directly in the lens | SUN FLARE | ×0.6 |
| Through a window | WINDOW GLARE | ×0.4 |
| At night, beyond the flash range | TOO DARK | ×0.1 |
| Same activity already in the van, or in another photo of the same photographer | SEEN IT | ×0.7, then ×0.5 |
| Practically the same photo again | THE SAME PHOTO | ×0 |

Two photos are the same when nobody could tell them apart: he does the same thing in the same place, it is day or night in both, and the camera is on the same side of him, with him about as tall and in about the same part of the frame (*proposed* limits: 3 m, 25°, 1.35 times as tall, a quarter of the frame). It compares with every photo in the van and with the photographer’s own ones, wherever they are. The photos that friends still carry don’t count, so two people who shoot at once are both right. Neither do ruined photos, and a photo worth at least twice as much as the first one always counts, so nobody is punished for improving a bad one. Another side, another distance or another moment of his day makes a new photo.

Bullseye and rule of thirds never apply together. The danger bonus starts 14 m from him, where he can already hit you with yogurt, and is complete at 5 m (*proposed*). Zooming in from a safe place earns the close-up, but not the danger.

### Three examples

- **Panic shot:** he is chasing you, half out of frame, while you sprint. 150 × 0.5 × 0.4 = **30 points**.
- **Close shot:** he is only standing there, but you are 6 m away and he fills half of the frame, on the grid and crouching. 100 × 1.5 × 1.65 × 1.45 × 1.25 = **449 points**, a little under four stars. With more zoom it gets them.
- **Dream shot:** he is petting his dog, he fills the frame, you are right next to him, on the grid and crouching. 450 × 1.5 × 2 × 1.5 × 1.25 = **2,531 points**.

### Feedback

The score lands right after the click as a fast, crunchy list. Bonuses slam in one by one with a stamp sound, penalties appear in red, and the total counts up. The printed photo then shows its stars and points, but the proof meter moves only when it is banked.

| Stars | Proof points (*proposed*) |
| --- | --- |
| 1 | Under 100 |
| 2 | 100 to 249 |
| 3 | 250 to 499 |
| 4 | 500 to 899 |
| 5 | 900 or more |

### Proof target

On the first level the target is 6,000 points for one player, plus 3,000 for each extra player (*proposed*). Four players need 15,000, or roughly two great photos each. It was half of that at first, and one good moment of his in front of three shots was enough to win.

## Bigfoot

Bigfoot is a huge, furry, light orange-brown gentleman who walks upright and only wants a quiet day at home. He is much faster than the photographers and jumps far higher. In the first version he is always controlled by AI.

### How he behaves

Bigfoot always drifts back to his daily routine, where the best photos are.

```mermaid
flowchart LR
    routine["Daily routine<br/>best photos"]
    suspicious["Suspicious<br/>sniffs and searches"]
    chase["Chase<br/>faster than you"]
    throw["Throw yogurt<br/>best type he carries"]
    celebrate["Celebrate<br/>your chance to run"]
    routine -->|hears a noise| suspicious
    suspicious -->|finds nothing| routine
    suspicious -->|spots someone| chase
    chase -->|loses sight| suspicious
    chase -->|in range| throw
    throw -->|misses| chase
    throw -->|hits| celebrate
    celebrate -->|done gloating| routine
```

A distraction pulls him out of a search or a chase. After a hit he always stops to celebrate, which gives the victim time to escape and everyone else a photo.

When he finds a photo on the ground, he walks to it and stomps on it. The ruined photo stays there with his footprint, but nobody can pick it up, so every dropped photo becomes a race.

### How he notices you

Whoever plays alone has nobody to distract him, so he gives up a search or a chase sooner: after 60% of the usual time (*proposed*).

- **Sight:** a vision cone, blocked by trees, rocks and bushes. It reaches 40 m by day and 26 m at night (*proposed*). Fog shortens it too.
- **Sound:** sprinting is loud, walking is moderate, and crouching is nearly silent. The camera shutter carries too.
- **Voice:** he hears players talking on voice chat and heads for the loudest one. Louder voices carry farther: about 8 m for normal talking and 25 m for shouting (*proposed*). Beyond that he hears nothing, so distant players can chat freely.
- **Flash:** at night it reveals your exact position.
- **His dog, Yogurt:** a small, cute alarm that barks at photographers. A dog treat makes a friend of it.

### His day

He moves between activities all over the map, so players learn his habits without being able to predict him exactly. He starts the day at the lake and walks around it for a while, so players can find him long before they find his cabin. On those walks he already does things worth a photo.

| Activity | Where | When (*proposed*) |
| --- | --- | --- |
| Waters plants | Garden by the cabin | Morning |
| Pets his dog | Anywhere outdoors | Morning and afternoon |
| Gathers ingredients | Forest | All day |
| Makes yogurt | Cabin | After gathering |
| Watches TV on the couch | Cabin | Afternoon and night |
| Washes his feet, skips stones | Edge of the lake | His first walks of the day |
| Dances | Lake shore | Rare, at sunset |
| Sleeps | Couch or under a tree | Rare, any time |

### Yogurt

The yogurt machine stays in the cabin, and he carries a limited supply. Special yogurts unlock as time passes.

| Yogurt | Unlocks | Effect (*proposed*) |
| --- | --- | --- |
| Plain | From the start | 3-second stun, covers the lens. Never runs out. From more than 6 m it flies faster, up to 22 m/s at 14 m |
| Sticky | 9 a.m. | 3-second stun, and leaves a puddle for 30 seconds. Anyone in it, Bigfoot too, keeps 40% of their speed and can't sprint or jump |
| Explosive | 5 p.m. | 5-second stun, launches everyone within 4.5 m of the blast. It blinks in the air |
| Giant | Finale only | Huge blast that sends the whole group flying: everyone within 7 m, with a 5-second stun |

### Ingredients

Berries, honey and mushrooms are easy to find around the forest. One of each makes a batch of three special yogurts (*proposed*): sticky ones until 5 p.m., explosive ones after that. He made the first batch of each kind the day before, and what he makes before 9 a.m. is ready then. Interrupting him before he finishes gathering or cooking leaves him without them. Players can hide in the berry bushes. Ingredients exist to get him out of the cabin, never to leave him helpless, which is why plain yogurt is unlimited.

### Scary and funny at once

Thumping footsteps shake the screen as he gets closer, and chase music kicks in when he sees you. Then he slips on a banana, poses for a second, or stops to argue with a cardboard cutout.

## The forest

The forest is one beautiful, well-lit map with the van at its south edge and Bigfoot’s cabin near the opposite end, under the mountain. The walk between them is where the tension lives. The path from the van first comes to the lake, about 60 m away, and then goes on for another 150 m to the cabin.

```text
 Red to yellow trees  -----  Green trees  -----  Blue to magenta trees

        /\      /\  /\    The mountain    /\   /\      /\
   ____/  \____/  \/  \__________________/  \_/  \____/  \____
  |                    +-----------------+                  |  ~ |
 T|      Pit    Rocks  | Bigfoot's cabin |  Landmark        | ~  |
 h|                    +-----------------+                  |  ~ | T
 e|                          :          Rocks               | ~  | h
  |     Rocks                 :                   Landmark  |  ~ | e
 c|                Pit       :     Landmark                 | ~  |
 l|                         :                               |  ~ | r
 i|   Landmark               :     Bigfoot, at 6 a.m.       | ~  | i
 f|                           :     ~~~~~~~~~      Pit      |  ~ | v
 f|                           :    ~   Lake  ~              | ~  | e
  |            Pit           :      ~~~~~~~~~      Rocks    |  ~ | r
  |                         :                 Pit           | ~  |
  |                         [ Van and spawn ]               |  ~ |
  +--------- players turn around ---|-----------------------+----+
                                    | road
  [ Studio (lobby) ]----------------+
```

The forest is about 270 m wide and 250 m deep. The order of the van, the lake and the cabin is fixed by the design. Everything else on this sketch is a *proposed* layout.

### Limits

The forest has no visible wall. Each side ends in something nobody would try to cross, and the trees go on behind it.

- **North:** a very high mountain, impossible to climb.
- **West:** a very steep cliff, with a valley far below.
- **East:** a wide river. Like the lake, it throws whoever goes in back to the shore.
- **South:** the road the van came from. Whoever walks out that way thinks “I can’t leave yet. I still have to prove that Bigfoot exists!”, turns around and walks back into the forest.

### Places

- **Bigfoot’s cabin:** a tiny, rustic cabin of chopped logs, with a TV, a couch and a very noticeable yogurt machine. Photos through its windows work, but glare keeps their score low.
- **Van:** the only place to bank photos, refill film and repair a camera.
- **Pits:** deep enough to trap you for a moment, with a ramp on one side to walk out. Bigfoot can fall in too.
- **Landmarks:** standing stones, a giant stump, a ring of huge mushrooms, a pile of logs or a giant boulder, so players can say where they are. They are all over the forest, with more of them near the cabin, like the fallen logs and the big rocks.
- **Rocks and bushes:** big rocks block his view and his throws, small rocks get in your way, and bushes hide you.
- **Lake and river:** whoever goes in deeper than their ankles gets thrown back to the shore, stunned, with their photos scattered around them. The boat on the lake is only decoration for now.

### Color

The grass is a rich green and the forest should feel mostly green up close. Each tree has a single color. Together they form a gradient with green in the middle, from the van to Bigfoot’s cabin. To the west it goes through yellow and orange to red, and to the east through turquoise and blue to magenta. It is visible from far away. The colors blend into each other: neighbors mix, and a few trees grow far from their own kind, so you see some red trees before you reach the red zone.

The fog is the turquoise of the sky, and it only starts far away, so everything around a player is clear. The grass is a darker version of the green trees. [palette.md](palette.md) lists every color.

The gradient also helps navigation: players can shout “he’s in the red trees!” and everyone knows where to look.

## Progression

Albums and achievements are the long-term goal. Albums unlock cosmetics and cameras, and achievements unlock characters. They change how you play and how you look but never make the proof meter fill faster by themselves.

### Albums

An album is a set of 3 to 5 specific photos. A photo counts for the player who took it once it is banked, even if a teammate delivered it. The first albums are easy, and later ones ask for rare moments.

These albums are *proposed*.

| Album | Photos needed | Reward |
| --- | --- | --- |
| Morning Jog | 3 of Bigfoot running | Simple hat |
| Green Thumb | 3 of him watering plants | Gardener outfit |
| Splash Zone | 3 of him celebrating a hit | Yogurt-stained camera skin |
| Best Friends | 3 of him petting his dog, one of them a bullseye | Steady camera |
| Couch Potato | 4 of him watching TV, one of them at night | Zoom camera |
| Night Shift | 4 different activities at night | Night camera |
| Secret Life | 5: dancing, sleeping, making yogurt, petting the dog, stuck in a pit | Golden camera skin |

### Cameras

Cameras are sidegrades: every strength has a cost. The table’s values are *proposed*, except the film of the standard and the Zoom camera, which is decided.

| Camera | Zoom | Film | Strength | Weakness |
| --- | --- | --- | --- | --- |
| Standard | Medium | 10 | Good at everything | Best at nothing |
| Zoom | High | 6 | Great framing from far away | Frequent trips to the van |
| Steady | Low | 10 | Smaller penalty for shooting while running | You must get close |
| Night | Medium | 8 | Longer flash range | The flash is seen from farther away |

### Levels

Every level uses the same forest with harder conditions and a higher proof target. Finishing one unlocks the next. The order and targets are *proposed*.

| Level | Condition | What gets harder | Proof target |
| --- | --- | --- | --- |
| 1 | Clear day | Nothing, this is the learning level | ×1 |
| 2 | Heavy rain | Drops on the lens; the rain hides footsteps, yours and his | ×1.2 |
| 3 | Heavy fog | You must get very close to see him | ×1.4 |
| 4 | Late start | The match begins at sunset, so most photos need the flash | ×1.6 |
| 5 | Night storm | Rain, fog and darkness together | ×2 |

### Characters

There will be about 8 characters to choose from, each one a different person. The man with the mustache, the Adventurer, is only the first. Everyone starts with him, and the others are unlocked with achievements (*proposed*: that he is the free one). Until there are achievements, all of them are open.

- A character only changes how you look. They all move, hide and take photos the same way.
- All of them are built on the same body: `BodyTemplate.blend` for men and `BodyTemplateFemale.blend` for women, which only differs in small things, like a softer jaw, a narrower waist and a small chest. So they share skeleton, height, animations and outfits. What makes each one different is the face, the hair, the skin and the clothes.
- Friends must recognize each other from far away, so each character has an outline of their own and one big garment that takes the player’s color, like the Adventurer’s sweater. Two players can choose the same character, and the same color too: the game calls them by their name.
- Every character can also be in a wheelchair, as a variant of them that nobody has to unlock. Players choose it in the studio, with their character and color. Any number of players can use one at the same time. It rolls by itself, as if they moved it with their mind, so their hands stay on the camera and the photos. It is only for the eyes: speed, size, jump, noise and what they see are the same as on foot. To crouch, they curve their back and lower their head.
- Other variants that Santiago has in mind: a prosthetic leg, and a missing hand.
- No pink, which is only for yogurt.

| Character | Who they are | Achievement that unlocks them |
| --- | --- | --- |
| The Adventurer | The worried man with the mustache and the knitted sweater | None, everyone has him |
| The Birdwatcher | A retired teacher who came for a woodpecker | **Field Guide:** 3 bullseyes of Bigfoot, each doing something different |
| The Disco Champion | The best dancer of a very small town | **Dance Partner:** 1 photo of Bigfoot dancing |
| The Explorer (*proposed*) | A mountain guide who never admits that she is lost | **Off the Map:** photos of Bigfoot at 3 different landmarks |
| The Painter (*proposed*) | She came to paint the lake, and somebody hairy keeps walking into it | **Still Life:** photos of Bigfoot doing 4 different things |
| The Rocker (*proposed*) | The singer of a band that nobody has hired yet | **Fan Club:** a photo with Bigfoot looking straight at the camera |
| Two more | To be decided | To be decided |

#### The Birdwatcher

She is about 70 and has looked for the same woodpecker for eleven years. Bigfoot keeps scaring it away, so this is personal.

- **Face:** pale, freckled skin with red cheeks, a small round nose, thin brows that are always raised, and huge round glasses. They are a pair that anyone can wear, and she can take them off.
- **Hair:** a cloud of silver curls, wide at the sides and low on top, with one blue feather stuck in it that she hasn’t noticed.
- **Clothes:** a puffy quilted vest in the player’s color over a checked flannel shirt with a big collar, olive trousers tucked into tall mustard socks, and hiking boots. Old binoculars hang from her neck, although Bigfoot is usually right behind her.
- **Scared:** her brows shoot up over the glasses. **Calm:** the look of a teacher who is waiting for silence.
- **From far away:** round hair, round glasses, round vest.

#### The Disco Champion

He is 25, won the dance contest of his town three times, and came straight from the party. He heard that somebody at the lake dances better than him.

- **Face:** dark brown skin, a wide nose, long sideburns, thick brows and a gap between his front teeth. No mustache.
- **Hair:** short, tight curls, with a striped sweatband around them.
- **Clothes:** a shiny zipped jacket in the player’s color, with two cream stripes down the sleeves and a huge pointed shirt collar over it. Cream trousers, very wide from the knee down, tan boots and a gold medal from the contest.
- **Scared:** all the confidence goes at once, with his mouth wide open. **Calm:** half-closed eyes, sure that everyone is looking at him.
- **From far away:** big collar, and trousers like two bells.

#### The Explorer (*proposed*)

She is 30 and a mountain guide. She has climbed everything around the lake, but nobody believes what she saw on the way down. She never needs a map, and she is lost quite often.

- **Face:** tanned skin with freckles, hazel eyes, a small nose, and an old scar through her right eyebrow that she explains differently every time.
- **Hair:** honey blond, parted at the side, with one thick braid over her left shoulder.
- **Clothes:** an anorak in the player’s color, with its hood down and leather patches on the elbows, over a striped sailor shirt. A leather belt with a pouch and a coil of orange rope, khaki shorts, thick wool socks and big boots with red laces.
- **Scared:** her brows go up and her mouth falls open. **Calm:** half-closed eyes and one raised brow, the one with the scar.
- **From far away:** the braid, the hood and bare knees.

#### The Painter (*proposed*)

Santiago asked for a very fair European woman with dark brown, subtly curly hair. The rest is a proposal. She is 26, and has started the same painting of the lake nine times. She has never finished it, because Bigfoot is in all of them.

- **Face:** very fair skin with rosy cheeks, brown eyes with long lashes, full dark brows, a beauty mark, and a smear of green paint that nobody has told her about.
- **Hair:** dark brown, parted on her left, in loose waves down to her shoulders. One thin lock always falls over her right eyebrow.
- **Clothes:** wide dungarees in the player’s color, with spots of all the paint she has used, over a cream sweater with a rolled neck. Turned-up legs, mustard socks and red canvas shoes. A wet brush hangs from a loop on her thigh.
- **Scared:** her eyes open wide under the lock of hair. **Calm:** one brow up, as if you were standing in front of her view.
- **From far away:** dark waves, pale face, wide legs.

#### The Rocker (*proposed*)

Santiago asked for a blond boy with a pompadour. The rest is a proposal. He is 22, sings in a band, and it takes him two hours to comb his hair. He isn’t afraid of Bigfoot, only of the wind.

- **Face:** fair skin with a few freckles, green eyes, straight brows, a dimple in his chin, and a smile that goes up on one side.
- **Hair:** a golden pompadour as tall as his forehead, combed back at the sides like the tail of a duck, with one curl that falls on his forehead on purpose. Under a hat it gets flat, and he knows.
- **Clothes:** a varsity jacket in the player’s color with cream leather sleeves, striped cuffs and a big red B that he says is for the band. A white T-shirt, blue jeans turned up at the bottom, and black and white shoes.
- **Scared:** his brows go up and the smile is gone. **Calm:** half-closed eyes and his left brow raised.
- **From far away:** the pompadour.

### Achievements

An achievement asks for something specific and unlocks a character. Most ask for certain photos of Bigfoot, which count like the ones in albums: for whoever took them, once they are banked. Others can ask for something that happens in a match, like winning a level (*proposed*).

Albums still unlock cameras and cosmetics. Both are always visible in the studio, so players know who they can unlock and how (*proposed*).

### Customization

Players can change their character, its color, hat, glasses, outfit, camera model, camera skin and stun animation. Every hat, every pair of glasses and every outfit fits every character.

Glasses are chosen apart from the hat and go with all of them: round, aviators, square, cat-eye and hearts. Everyone has them from the start (*proposed*). The lenses of the aviators and the hearts are dark and hide the eyes; the others are only frames. The Birdwatcher came with the round ones, so she wears them until the player chooses something else, which can also be no glasses at all.

The selection screen is in the studio. First each player chooses a character and a color, and writes their name, which is the one of Steam if they write nothing. Then they choose what to wear. The whole group poses there, each character in their own way, and everyone sees the others change. Bigfoot’s fur, cabin decor and yogurt colors come when he becomes playable.

### The studio

The studio walls fill with the group’s best photos, turning the lobby into a shared memory of past matches.

### What is saved, and where

| Saved on the host’s computer | Saved on each player’s computer |
| --- | --- |
| The group’s studio and wall photos | Album and achievement progress |
| Levels unlocked by the group | Unlocked characters, cameras and cosmetics |
| | The bag they packed last time |

A player who starts a new game, alone or with other friends, keeps everything they have unlocked.

## Look, sound and UI

The game feels like a 1970s scrapbook: paper, tape, stamps and handwritten notes. Nothing looks modern, which is also why photos must be carried by hand.

### On screen

The HUD is almost empty. Only the proof meter and the distraction slots stay on screen.

| Information | Where the player sees it |
| --- | --- |
| Film left | Counter on the camera body |
| Camera damage | Cracks on the camera |
| Time | A clock on a strip of paper, in the corner, and the sky |
| Flash on | Small yellow light on the camera; an icon in the viewfinder |
| Photos carried | The real photos in your hand, each with 1 to 5 stars |

### Viewfinder

Raising the camera shows a rule-of-thirds grid, a vignette, color aberration at the edges, the zoom level, film left and the flash icon. Looking straight at the sun puts a flare across the middle of the view.

### Palette

| Color | Hex | Use |
| --- | --- | --- |
| Cream | #FFF3DC | Paper and backgrounds |
| Dark brown | #3B2A20 | Text and outlines |
| Bigfoot orange | #E8843C | Bigfoot, buttons and highlights |
| Forest teal | #2F7F79 | Secondary elements |
| Yogurt pink | #F7A8C4 | Yogurt only, so pink always means danger |

Score penalties use a strong red that appears nowhere else in the UI.

### Fonts

Lilita One for chunky titles and score bonuses. Patrick Hand for notes, menus and body text.

### Newspaper

Every match ends on a front page.

- **Win:** “BIGFOOT IS REAL!” with the group’s best photo and the photographer’s name.
- **Loss:** “HIKERS FOUND COVERED IN YOGURT” with a picture of the most embarrassing stun.

### Sound

- **Proximity voice chat** is a core feature. Voices fade with distance, so a friend’s scream trails off as they fly away. Bigfoot listens too, so whispering matters.
- Bigfoot’s footsteps tell players how close he is before they see him.
- Music is calm while exploring and turns frantic during a chase.
- The shutter, print and score sounds should feel mechanical and satisfying.

## Technical

One player hosts the match, and friends join through Unity’s services. There is no dedicated server and no Photon.

- **Networking:** Netcode for GameObjects with Relay and Lobby. If the host leaves, the match ends.
- **Authority:** the host runs Bigfoot, the clock, the proof meter and the ingredients.
- **Photos:** each photo is taken and scored on the photographer’s computer, then sent to the others as a small compressed image so everyone can see it in their hand. Copying the frame already on screen avoids rendering the scene twice (*proposed*).
- **Voice:** proximity chat, with Unity Vivox as the *proposed* service.
- **Bigfoot’s hearing:** each player’s computer measures its own microphone volume and sends only that number to the host, which steers Bigfoot. A microphone calibration in the settings keeps loud and quiet headsets fair.
- **Input:** the new Input System, with keyboard and gamepad mapped from the first build.
- **Languages:** all text lives in one easy-to-edit table per language, with Unity’s Localization package *proposed*. No words are painted into images, including newspaper headlines.

### Performance

The target is about 30 fps on Ultra at 1920×1080 on an Intel Iris Xe, which leaves 33 ms per frame. The project’s stress scene already takes 27 ms on Ultra, so the forest needs care from the start.

- Viewfinder effects, sun flare and weather run at full quality on Ultra and get simpler on lower settings.
- Fog, rain and yogurt on the lens cover large parts of the screen, which is the most expensive thing for this hardware. Test each one in a build before polishing it.
- Single-color trees can share materials, which keeps a dense forest affordable.

## Scope

The first playable should answer one question: is it fun to sneak up on Bigfoot, take a photo, and run?

### Build order (*proposed*)

1. **Core loop, two players online:** movement, camera, scoring, Bigfoot walking, chasing and throwing plain yogurt, a van to bank photos, and a gray-box forest.
2. **Full match:** day-night cycle, proof target, film, camera damage, all yogurts, ingredients, finale and newspaper.
3. **Personality:** Bigfoot’s activities, his dog, distractions, proximity voice and the real forest.
4. **Progression:** albums, achievements, characters, cameras, cosmetics, studio and saves.
5. **Levels:** rain, fog, late start and night storm.

### Later, not in the first version

- A player controlling Bigfoot, with his own upgrades and cosmetics
- A backup camera, if playtests show one is needed
- Photo chests around the map as extra banking points
- New maps
- An interactive boat

### Open questions

- [x] What happens if 3 a.m. arrives after the proof meter is full but before the van leaves? Nobody loses: the van can still leave.
- [x] What is the dog’s name? Yogurt.
- [ ] Who are the other five characters, and what unlocks them?
