# Palette

Every color in Don't Mess With Big Foot. Check here before giving a color to anything new, and add a new color here in the
same commit.

The colors of the forest live in `ArtSource/Forest/palette.json`, which Blender and Unity read. To change one:

1. Change it in `palette.json` and here. A test fails if a color of that file is missing here.
2. If it is in a painted texture (grass, dirt, bark, wood, boat), run `paint_textures.py`,
   `paint_boat.py` or `ArtSource/Cabin/paint_home.py`.
3. In Unity, use **Tools > Big Foot > Rebuild Game Scene**.

On the screen, colors look different from these values: the sun, the shade and the fog change them.

## Trees

Each tree has a single color, and all of them together make a gradient from west to east, with the green in the middle,
where the van, the path and the cabin are. The limits between colors are not straight, the colors next to each other mix, and about 1 in 7 trees can
grow far from its own kind. `HueAt` in `Assets/Editor/ForestBuilder.cs` decides it. Bushes and fallen leaves use the same
colors.

| From west to east | Color | Hex |
| --- | --- | --- |
| 1 | Crimson | #DE3A72 |
| 2 | Red | #DF3F38 |
| 3 | Red orange | #EA6230 |
| 4 | Orange | #F28A2C |
| 5 | Amber | #F7AE30 |
| 6 | Yellow | #F8D23C |
| 7 | Lime | #B2D338 |
| 8 | Bright green, at the cabin | #6FCB3A |
| 9 | Emerald | #48C463 |
| 10 | Sea green | #35C08A |
| 11 | Turquoise | #2BB8CB |
| 12 | Blue | #4A98F0 |
| 13 | Indigo | #7678EE |
| 14 | Violet | #A95FE2 |
| 15 | Magenta | #D64ABB |

## Grass

The same green as the trees around the cabin, darker.

| Name | Hex | Use |
| --- | --- | --- |
| `grass` | #498526 | The ground and the tufts |
| `grassDark` | #33691A | Darker strokes, and the damp wood of the boat |
| `grassLight` | #5FA334 | Lighter patches, and the light that comes up from the ground |

## Sky, fog and light

The fog is always the color of the sky at the horizon, so far away trees melt into it without a line.

| Name | Hex | Use |
| --- | --- | --- |
| `horizon` | #84D8E6 | The sky at the horizon, and the fog |
| `skyTop` | #4FBCE0 | The sky overhead |
| `sun` | #FFF1D6 | Sunlight |
| `shade` | #C4D0D6 | Light that reaches the shaded side of things |

These are the colors of a clear day, from 8 a.m. to 4:30 p.m. The rest of the day has its own, in `day`. In between, each one
changes little by little into the next. There is no pink in the sky, because light pink is only for yogurt. Orange and blue easily mix into
pink, so at sunset the sky overhead is closer to teal.

| Hour | Horizon and fog | Sky overhead | Light | Shade |
| --- | --- | --- | --- | --- |
| 6 a.m., sunrise | #F0D9A0 | #7CCBE0 | #FFD59A | #C9C0C4 |
| 6 p.m., golden hour | #F0CC70 | #58B8D0 | #FFC56E | #C8BCB4 |
| 7 p.m., sunset | #EE9A48 | #2F9A9E | #FF8C4A | #9A8CB0 |
| 7:30 p.m., the sun is gone | #645C84 | #2A5A86 | #FF8C4A | #7C7AAE |
| From 8:30 p.m., moonlight | #27487A | #101F4E | #A9C4FF | #4F669C |

To change only them in Unity, use **Tools > Big Foot > Rebuild Day In Scene**.

Rain and fog have no sky of their own: they make the one of each hour more gray, and rain also tints it. Fog always keeps the
color of the horizon, and there it covers the sky overhead too. `DayLook.cs` mixes them. After changing `rainDrop`, use
**Tools > Big Foot > Rebuild Weather In Scene**, which also does the sky.

| Name | Hex | Use |
| --- | --- | --- |
| `rainSky` | #A3B0B6 | Darkens and cools the sky and the fog in heavy rain, by day more than at night |
| `rainDrop` | #DCEBF2 | The drops in the air. The ones on the lens take the color of the sky |

## Wood

**The boat is the reference for everything made of wood.** The cabin uses the same colors and the same painted fibers: its
logs are hewn flat with an axe, with light, worn ridges and patches of bark in `bark` and `barkDark`. The clay between them is
`dirt`, the stones of the chimney are `rock` with a little `cream`, and the moss is the grass texture.

| Name | Hex | Use |
| --- | --- | --- |
| `barkLight` | #A5744E | Boat: planks, floor and seat, mixed with `bark`. Trunks: raised parts |
| `bark` | #7C5038 | Boat: frame, mixed with `barkLight`. Trunks: main color |
| `barkDark` | #4A2D20 | Grooves, knots and dirt, on the boat and the trunks |
| `tan` | #DDB47C | Boat: worn edges and light strands. Also the oars and the light mushroom caps |
| `wood` | #A97B50 | Oars and fences |
| `woodDark` | #6B4830 | Gaps between the fibers of the fences |

With all its paint and shade, the middle color of the boat's texture is #65432C. Its light wood is around #A37752 and its
dark wood around #4B2819.

## Earth and stone

| Name | Hex | Use |
| --- | --- | --- |
| `dirt` | #B07C50 | Path, road, pits and shore |
| `dirtDark` | #865738 | Darker strokes |
| `dirtLight` | #CB9C6C | Lighter strokes, and the cut of the stumps |
| `rock` | #9C948C | Rocks, the cliff, the mountain, and the nails of the boat |
| `stone` | #B48A63 | Flat stones on the path |
| `snow` | #EEF4FA | The top of the mountain |

## Water

| Name | Hex | Use |
| --- | --- | --- |
| `waterShallow` | #4FC3D9 | At the shore |
| `water` | #128CBE | Between the shore and the middle |
| `waterDeep` | #04486F | In the middle |
| `foam` | #FBF7EC | Foam, white caps and bubbles |

## Small things

| Name | Hex | Use |
| --- | --- | --- |
| `cream` | #EBDCBE | Mushroom stems and dots, the band of the pot in the boat, and very worn wood |
| `cap` | #C4452F | Red mushroom caps, and the pot |
| `red` | #B5452B | The pot, mixed with `cap`. Leaves in the `.blend` files |
| `orange` | #DC7A33 | Leaves in the `.blend` files only |
| `gold` | #DDB242 | Leaves in the `.blend` files only |
| `yogurt` | #F7A8C4 | **Yogurt only**, because light pink means danger. The magenta trees are much darker on purpose |
| `berry` | #5350C9 | The berries that Bigfoot puts into his yogurt |
| `honey` | #F59E17 | Honey, very shiny |
| `straw` | #DDA548 | The beehive |
| `comb` | #F6C648 | The wax of the honeycomb |
| `yogurtSticky` | #F2A052 | Sticky yogurt, with honey |
| `yogurtExplosive` | #E8386E | Explosive yogurt. In the air it blinks between this and white |

## Things to throw, tools and the garden

From `ArtSource/Things/paint_things.py` and `draw_cutout.py`. The cardboard Bigfoot is drawn with the fur of Bigfoot and two
lighter tones, #C98240 and #E0A560. Their wood
is the one of the boat, and their metal is the one of his home.

| Name | Hex | Use |
| --- | --- | --- |
| `banana` | #F4CB3C | The peel |
| `bananaInside` | #F7EBBB | The peel from inside |
| `rubber` | #F3DFA2 | The chicken that squeaks |
| `biscuit` | #C98B4A | The treat of the dog |
| `biscuitDark` | #8E5527 | Its baked edges |
| `cardboard` | #C39A66 | The cardboard Bigfoot, from behind and at its edges |
| `cardboardDark` | #94693E | Its folds |
| `leather` | #8C5630 | Straps of the clothes |
| `tomato` | #D8402C | Tomatoes |
| `pumpkin` | #EE8326 | Pumpkins |
| `carrot` | #F2923A | Carrots |
| `petal` | #FBC531 | Sunflowers |
| `leaf` | #4E9A34 | Leaves and stalks |
| `leafLight` | #8CC63F | Cabbages and young leaves |
| `denim` | #3E5F96 | The cloth of the bucket hat |
| `soil` | #6B4429 | Wet earth |
| `soilDark` | #43291A | Its furrows |

The trees and bushes still open in Blender with their old autumn colors. In the game, Unity gives each one a color from the
gradient.

## Bigfoot's home

From the seventies, and worn. The wood of the furniture is the one of the cabin.

| Name | Hex | Use |
| --- | --- | --- |
| `couch` | #2E8078 | The corduroy of the couch |
| `couchLight` | #57AFA0 | Its ribs and seams, and the green stains on copper |
| `couchDark` | #1B4F4E | Between its ribs |
| `enamel` | #E8853D | The TV, and the lid and the tap of the yogurt machine |
| `copper` | #C06A3C | Pipes, rings and buttons |
| `metal` | #A3ADB0 | The tin of the yogurt machine and the antenna |
| `metalDark` | #5E686C | Its rivets and stains |
| `screen` | #5C8578 | The TV when it is off |
| `screenDark` | #1E2C2C | The edge of its screen |

The cartoon on his TV, from `Assets/Shaders/PaintedModel.shader`, and its light, from `Assets/Editor/BigFoot/RoutinePlaces.cs`. The
screen makes the colors of the cartoon a third brighter.

| Name | Hex | Use |
| --- | --- | --- |
| Glow | #A8DCE8 | The light of the TV on the room |
| Show | #8CCCDB | Sky of one scene |
| Show | #458F94 | Its hills |
| Show | #215C5C | Its meadow |
| Show | #F5B26B | Sky of the other scene |
| Show | #9E525C | Its hills |
| Show | #572E47 | Its meadow |
| Show | #FFEDC7 | Sun |
| Show | #E85421 | The ball that jumps |

## Bigfoot

From `ArtSource/BigFoot/build_bigfoot.py`.

| Part | Hex |
| --- | --- |
| Fur, from dark to light | #6B3416, #7A3F19, #874A1D, #965523, #A8632A, #B97236 |
| Skin | #DDA173 |
| Blush | #C8744A |
| Lips | #B06A4C |
| Mouth | #2A0D09 |
| Eyes, and their glow | #2B1711, #4A2715 |
| Light in the eyes | #F2E8D8 |

The loose hairs in the boat (`fur`) use #874A1D, #A8632A and #B97236.

## Adventurer

From `ArtSource/Adventurer/textures.py`.

| Part | Hex |
| --- | --- |
| Skin | #D2A077 |
| Cheeks | #CC7850 |
| Eyelids | #BF8259 |
| Nose | #D4835C |
| Lips | #B8745A |
| Mouth and tongue | #3A1411, #B5524C |
| Teeth | #F0E6D0 |
| Eyes, iris and pupil | #F3E9D6, #3B2416, #0B0706 |
| Hair, with its dark and light strands | #2E261C, #17130E, #4C3E2A |
| Sweater | #C4502B |
| Collar | #C0A268 |
| Shirt | #A98A56 |
| Trousers | #5F4A33 |
| Boots and soles | #5A3320, #2E2018 |

## Birdwatcher

From `ArtSource/Birdwatcher/paint.py`. Eyes, mouth and teeth are the ones of the Adventurer.

| Part | Hex |
| --- | --- |
| Skin | #E3BC9B |
| Cheeks | #D0694A |
| Eyelids | #CF9A78 |
| Nose | #DB8E6C |
| Lips | #B56A55 |
| Hair, its dark and light strands | #84827F, #F1EEE6 |
| Eyebrows, dark and light | #6B675F, #ABA69B |
| Vest. In the game it takes the player's color | #2F7F79 |
| Shirt, its checks and its thin lines | #E8DCC0, #9A3B2A, #4A3A2C |
| Trousers | #6B6A3A |
| Socks and their stripes | #D9A032, #F0E3C4 |
| Boots, laces and soles | #6B3F24, #D8B36A, #3A2A1E |
| Binoculars, leather, metal and glass | #3A2418, #2B2A2C, #7FB0B8 |
| Feather, its tip and its quill | #2F74C0, #1C2F55, #DCE6EE |

## Disco Champion

From `ArtSource/DiscoChampion/paint.py`.

| Part | Hex |
| --- | --- |
| Skin, and the palms of his hands | #8A5536, #C58E68 |
| Cheeks and forehead | #A04E34, #B07450 |
| Eyelids | #6A3D27 |
| Nose | #95583A |
| Lips | #9A5346 |
| Mouth and tongue | #34110F, #B5524C |
| Teeth | #F4EBD8 |
| Hair, its dark and light strands | #140C0A, #5A3A29 |
| Jacket. In the game it takes the player's color | #7A45A8 |
| Stripes of the jacket, and the base of the shirt | #F3E6C8 |
| Collar and trousers | #F3E6C8, `cream` |
| Print of the shirt, and the lines of the collar | `enamel`, #6B3A22 |
| Sweatband | `enamel`, `cream`, `couch` |
| Medal: gold, its middle and its star | #F0B52E, #C98A1E, #FFDF7E |
| Ribbon | `cap`, #F3E6C8 |
| Zip | `metal`, `metalDark`, #E4E9E8 |
| Boots and soles | #A86E38, #3B2319 |

## Explorer

From `ArtSource/Explorer/paint.py`. Mouth, teeth, pupils and the white of the eyes are the ones of the Adventurer.

| Part | Hex |
| --- | --- |
| Skin, its freckles and the scar | #D0966C, #9A5632, #E9B795, #D9A27C |
| Cheeks | #C76848 |
| Eyelids and lashes | #B5774F, #3A2115 |
| Nose | #D38460 |
| Lips | #B85C4A |
| Eyes: iris, dark and light | #4A4A22, #9A8A3E |
| Hair, its dark and light strands | #8F5A1F, #F2C668 |
| Eyebrows, dark and light | #5E3A18, #96682C |
| Anorak and hood. In the game they take the player's color | #3F74C4 |
| Shirt and its stripes, cords and the inside of the hood | #F1E7D0, #2C3E63 |
| Leather: belt, elbows, pouch and its stitches | #6B4226, #8A5A34, #7D5230, #D8B36A |
| Buckle and buttons | #D8A440 |
| Zip | #5E686C, #E4E9E8 |
| Rope | #E0622C, #F1E7D0 |
| Shorts and their buttons | #9A8452, #4A3420 |
| Socks, their stripes and flecks | #E9DCC0, #C4452F, #2E8078, #8A7454 |
| Boots, worn toes, collar, laces, seams and soles | #B9762F, #DDA868, #5A3A22, #CF3F2C, #E3C083, #33261D |
| Hair tie | #C4452F |

## Painter

From `ArtSource/Painter/paint.py`. Mouth and teeth are the ones of the Adventurer.

| Part | Hex |
| --- | --- |
| Skin, cheeks and nose | #FACDB2, #E87660, #F0A084 |
| Eyelids, lashes and lips | #E2A48A, #2A1A14, #C4625A |
| Freckles and beauty mark | #B98468, #5A3426 |
| Eyes, dark and light | #4A2614, #A8683A |
| Hair and eyebrows, dark and light strands | #21120C, #7A4C32 |
| Sweater and its stripes | #F0E4CC, #2E8078, #E8853D |
| Dungarees. In the game they take the player's color | #3F74C4 |
| Their stitches, buttons and turned-up legs | #E3B45A, #D8A440, #C9D6E2 |
| Spots of paint | #2E8078, #F0B52E, #E8853D, #F3E6C8, #C4452F, #2F74C0, #6FA83A |
| Brush: handle, metal and bristles | #D8A440, #A3ADB0, #2E8078 |
| Socks | #D9A032 |
| Shoes, their rubber, line and soles | #C4452F, #F3E9D6, #2C3E63, #E9DFC8 |

## Rocker

From `ArtSource/Rocker/paint.py`. Mouth and teeth are the ones of the Adventurer.

| Part | Hex |
| --- | --- |
| Skin, cheeks and nose | #F2BA90, #D9765A, #E69470 |
| Eyelids, lips and freckles | #D8946C, #C07460, #B97A54 |
| Eyes, dark and light | #2E5E58, #8CC4A4 |
| Hair, its dark and light strands | #A8752A, #FBDF8C |
| Eyebrows, dark and light | #6E4C22, #B5873F |
| Jacket. In the game it takes the player's color | #3F74C4 |
| Its sleeves, stripes and buttons, and the letter | #F3E6C8, #C4452F |
| T-shirt and socks | #F4EFE2 |
| Jeans, where they are worn, stitches and turned-up legs | #2F4870, #7E9CC4, #E3A94A, #A9BCD0 |
| Shoes and soles | #2A2426, #F4EFE2, #E9DFC8 |

## Glasses

From `ArtSource/Glasses/paint_glasses.py`. Anyone can wear them. None is pink, which is only for yogurt.

| Part | Hex |
| --- | --- |
| Round ones, dark and light | #3A190C, #9C4E1E |
| Aviators: wire, its shade and its shine | `gold`, `bark`, `sun` |
| Aviators: lenses, from top to bottom | `screenDark`, `screen` |
| Square ones | `vanBlack`, `barkDark` |
| Cat-eye ones | `couch`, `couchDark` |
| Hearts: frame | `cap`, `red` |
| Hearts: lenses, from top to bottom | `barkDark`, `cap` |
| The light in the lenses | `foam`, `horizon` |

## Van

From `ArtSource/Van/paint_van.py`. The paint is worn, with the same brush strokes as the cabin.

| Name | Hex | Use |
| --- | --- | --- |
| `vanCopper` | #B84F24 | Its paint |
| `vanBlack` | #1E1A1B | Hood, tires and rubber |
| `vanGlass` | #29333B | Windows |

Its stripes are `cream`, `petal`, `enamel` and `cap`, its chrome is `metal`, and the sunset on its side goes from `petal` to `cap`.

The wheelchair, from `ArtSource/Wheelchair/paint_wheelchair.py`, is as old as the van and has its colors: `vanCopper` and its
stripes on the pipes, `leather` and `tan` on the seat, `vanBlack` on the tires and `metal` where the feet are.

The studio, from `ArtSource/Studio/paint_studio.py`, has no colors of its own: its walls are planks of the same wood, and the rest
comes from the tables above.

## Gray-box models

From `ArtSource/Props/build_props.py`. Temporary, until the final models replace them.

| Thing | Hex |
| --- | --- |
| Cabin logs. **To be replaced by the wood of the boat** | #734729 |
| Cabin floor and roof. **To be replaced by the wood of the boat** | #543829 |
| Couch | #2E8078 |
| Metal of the TV and the yogurt machine | #9EA8AD |
| Orange of the TV and the yogurt machine | #E8853D |
| TV screen | #211F1F |
| Photographer: skin, trousers | #DEA880, #40455C |

## Players

What a player can choose for the clothes of their character, from `Assets/Scripts/Game/Characters/ClothesColor.cs`. Whoever hasn't
chosen has the one of their place in the group.

| Place | Color | Hex |
| --- | --- | --- |
| 1 | Teal | #2E8078 |
| 2 | Yellow | #EDC23B |
| 3 | Blue | #456BBF |
| 4 | Red | #BF4538 |
| 5 | Purple | #8C5CA8 |
| 6 | Cream | #EDE8D6 |
|  | Green | #5B9A3C |
|  | Sky blue | #62B6DC |
|  | Navy blue | #2B3A67 |
|  | Burgundy | #7A2438 |
|  | Olive | #8A8B3A |
|  | Charcoal | #43484F |

## Interface

From the [GDD](GDD.md). The viewfinder, the score and the prompts use the first two.

| Name | Hex | Use |
| --- | --- | --- |
| Cream | #FFF3DC | Paper and backgrounds |
| Dark brown | #3B2A20 | Text and outlines |
| Bigfoot orange | #E8843C | Bigfoot, buttons and highlights |
| Forest teal | #2F7F79 | Secondary elements, and the proof meter while it fills |
| Bright teal | #37958E | The button that goes on, while it is chosen |
| Yogurt pink | #F7A8C4 | Yogurt only |
| Bonus | #D9691E | Multipliers, buttons and the full proof meter, on paper. Bigfoot orange, darker, to be readable on cream |
| Penalty | #D3202A | Whatever takes points away |
| Kraft paper | #C49C6A | The pages of the scrapbook, behind the photo wall and the albums |
| Tape | #E6CF96 | The tape that holds the photos |
| Flash yellow | #FFD23F | The flash in the viewfinder, on or ready |

## Photos

From `ArtSource/Interface/paint_interface.py` and `Assets/Scripts/Game/Photos/PhotoPrint.cs`.

| Name | Hex | Use |
| --- | --- | --- |
| Ink | #3B2A20 | The points under the picture |
| Film | #38332C | The picture before it develops |

## Adventurer

| Name | Hex | Use |
| --- | --- | --- |
| Wool | #9A3C20 | His sweater in the texture. In the game it takes the player's color |
