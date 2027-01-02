# Gameplay to-do: suggestions from the playtests

What the agents that playtest the game would change, and why. These are **suggestions**: [GDD.md](GDD.md) still says what the
game is, and [TO-DO.md](TO-DO.md) what is being built.

**To use it:** Santiago picks one. It then gets a number in `TO-DO.md` like any other feature, and its line here says which one.
When it is done, mark it `[x]`. Rejected ones stay here with the reason, so nobody suggests them again.

**Size:** S is a number or a few lines, M is a small feature, L needs models, new systems or a design decision.

## What the matches say

85 matches that bots finished on 2026-12-31 and 2027-01-01, most of them with 2 players.

| What | Measured |
| --- | --- |
| The match with 2 players and the normal clock | Ends around 9 a.m., after 2 minutes. The GDD wants 10 to 15 |
| Matches that got to the afternoon, and to the night | 19 and 5 of 85 |
| Plain yogurts that hit | 59% of 953, against bots that never dodge on purpose |
| Giant yogurts that hit | 94% of 142 |
| From a full meter to the van leaving | 24 seconds, and the engine alone takes 15 |
| The fewest shots left in a camera during a match | 12 of 15 in the median, and never under 9 |
| Cameras that broke at some moment | 136 of 215 |
| Time Bigfoot spends celebrating | 18 to 24%, the most after walking |
| Time he spends on what is worth the most: TV, dog, dancing, sleeping | About 2% |
| Slips on a banana | 10 photographers and 2 times Bigfoot, of 45 bananas |
| Times that somebody turned his TV on | 1 |

With the target and the repeats of 2027-01-01 (G1 and G13), two bots win between 11 a.m. and noon. One alone always lost, in 4
matches, because its only repair was used up and the camera broke again.

**Read it with care.** The bots always know where Bigfoot is, aim well and don't get scared, so they are faster than people. They
also don't dodge, hide or talk. What people would do in each case is the common sense of the agents, not a measurement.

## Do these first

The five that would change most for the least work:

1. **G1** The proof target is too low: most matches end in the morning. Done.
2. **G20** Plain yogurt flies too slowly from far away. Done.
3. **G13** Three photos of the same thing in one hand all pay in full. Done.
4. **G41** The special yogurts come too late. Done.
5. **G29** Bananas punish friends more than Bigfoot. Done.

## 1. The shape of the match

- [x] **G1** `S` Raise the proof target, to about 6,000 for one player and 3,000 for each extra one, and measure again. *Why:*
  two bots win at 9 a.m. The whole day cycle, the special yogurts, the flash and his best moments are after that, so most of the
  game is never seen. Asked by Santiago. Done in 2.8.
- [ ] **G2** `M` Ask for variety too: the meter only fills to the end with photos of at least three different activities. *Why:*
  now the best plan is to annoy him next to the lake and photograph him running and celebrating. His daily life, which is the
  heart of the game, is optional.
- [ ] **G3** `M` Give each match one assignment from the newspaper, for example "we need him with his dog", which pays double.
  *Why:* it gives the group something to talk about in the van and makes two matches on the same level different.
- [ ] **G4** `S` Make the target grow less for the fifth and sixth player. *Why:* they all photograph the same Bigfoot and share
  the penalties for repeating, so each extra player adds less proof than the one before.

## 2. Studio and packing

- [x] **G5** `M` Choose the camera and the distractions together, before the van. *Why:* the distractions were random, so nobody
  could make a plan. Asked by Santiago. Done as 4.11.
- [ ] **G6** `M` A fifth and a sixth distraction that albums unlock, for example a whistle and a bag of berries. *Why:* with
  four things and three slots people find their favorite bag in two evenings. New tools are a better prize than another hat.
- [ ] **G7** `S` Show the next album that is almost finished on the packing page. *Why:* whoever needs one more photo of the TV
  packs differently. Now the albums are on another page and people forget them.
- [ ] **G8** `M` A practice target in the studio: a cardboard Bigfoot to photograph, which shows the score. *Why:* framing, zoom
  and crouching are worth up to five times the points, and now people learn them while he runs after them.

## 3. Arrival and scouting

- [ ] **G9** `S` Keep him at the lake, but start him on a random side of it and sometimes with his back to the path. *Why:* he
  always starts at the same point, so from the third match on people run straight there. The bots take their first photo after
  21 s.
- [ ] **G10** `M` Leave fresh traces: footprints that fade, yogurt drips, a bush that has just been picked. *Why:* when people
  lose him there is nothing to follow, and walking through an empty forest is the dullest part. Tracking him is also more fun
  than a marker.
- [ ] **G11** `S` His footsteps and humming should tell the direction from further away when he is calm. *Why:* hearing him
  before seeing him builds tension, and in first person the ears are the only radar.
- [ ] **G12** `M` A paper map in the van, with the landmarks, which a player can look at but not carry. *Why:* "he is at the
  giant stump" only works if everyone knows where that is. Leaving it in the van keeps the forest mysterious.

## 4. Taking photos

- [x] **G13** `S` Count the photos in the hand for SEEN IT, and not only the ones in the van. *Why:* three photos of him
  celebrating, taken one after another, all pay in full if they are delivered together. That is the opposite of waiting for a
  rare moment. Asked by Santiago. Done in 1.10, and practically the same photo is worth nothing now.
- [x] **G14** `S` Give 8 to 10 shots instead of 15, and the Zoom camera 6. *Why:* nobody ever used more than 6 shots of a full
  camera, so film decides nothing. With less, each click is a small bet, as the GDD wants. Done in 2.4.
- [x] **G15** `S` Celebrating should pay 150 instead of 250. *Why:* he celebrates a fifth of the match, in the open, standing
  still and paying no attention. It is the safest photo and pays more than gathering. Done in 1.10.
- [ ] **G16** `M` A bonus for two things at once: a teammate flying behind him, the dog in the photo, his reflection in the
  lake. *Why:* the funniest photos are the ones with something else in them, and now the score ignores that.
- [ ] **G17** `S` When a photo scores little, say the one thing that would have helped most, for example "closer" or "wait until
  he stops". *Why:* the list has many lines and disappears quickly. New players see a low number and don't learn.
- [ ] **G18** `S` Hold the breath: stand still and crouched for two seconds and the viewfinder stops moving. *Why:* patience has
  no reward you can feel. It also keeps people in danger for two seconds more, which is the fun.

## 5. Sneaking and being chased

- [ ] **G19** `M` Show how much he suspects with his body, readable from 30 m: ears up, then a tall sniff, then the head
  turning. *Why:* he already stops and searches when he glimpses someone, but from far away or through the viewfinder that is
  hard to tell from his normal walk. People should be able to think "stop now", or being caught feels like bad luck.
- [x] **G20** `S` Throw plain yogurt faster from far away: 15 m/s up to 6 m, rising to 22 m/s at 14 m. *Why:* from 14 m it flies
  for almost a second. Somebody who steps aside when he lets go needs a third of a second to be safe, so beyond 9 m it is too
  easy to dodge. Close up it should stay as it is. Done in 1.18.
- [ ] **G21** `S` Make him wait longer, 2.2 s instead of 1.6, after a yogurt that misses. *Why:* it goes with G20. If the yogurt
  is harder to dodge, a good dodge has to buy time to run.
- [ ] **G22** `S` Let him lose people sooner if they crouch in a bush that he didn't see them enter. *Why:* hiding is the only
  defense that costs nothing, and people only use it if it works the first time they try.
- [ ] **G23** `M` Sprinting for more than 6 s makes the photographer pant, which he hears from twice as far. *Why:* there is no
  cost for running everywhere, so nobody walks. A noise fits the game better than a bar on the screen.
- [ ] **G24** `S` Don't let him chase the same person three times in a row if somebody else is near. *Why:* he always goes for
  the nearest one he sees, so the player who is worst at escaping gets every yogurt and has the least fun.

## 6. Getting hit and standing up

- [x] **G25** `S` Four cracks instead of three before the camera breaks with 1 or 2 players. *Why:* more than half of the
  cameras broke at some moment. In a small group, that leaves somebody with nothing to do for a good part of a short match.
  Done in 2.5.
- [ ] **G26** `M` Something to do on the ground: shout, wave to attract him, or roll to one side. *Why:* three to five seconds
  of waiting, every 15 seconds in a bad match, is the part that people will complain about.
- [ ] **G27** `S` Scatter the photos in the direction of the flight, further for stronger yogurts. *Why:* now they fall around
  the victim, who picks them all up. Having to choose which one to save, or asking a friend, is the better story. Santiago
  thought of photos that an explosive yogurt ruins. This one costs as much, but people can still do something about it.
- [ ] **G28** `S` Helping someone stand up halves the time on the ground. *Why:* it is the simplest cooperation there is, and it
  brings the rescuer into danger too.

## 7. Distractions

- [x] **G29** `S` Show the banana to friends with a small glint, and make him step on it more: 1.3 m instead of 0.95 m for his
  foot. *Why:* five times as many friends slipped as Bigfoots. A trap that almost never works on him is only a prank.
  Done in 3.10.
- [ ] **G30** `S` Throw the toy and the cardboard Bigfoot further, 20 m instead of 12 at most. *Why:* they pull him to where
  they land. So close to whoever threw them, they bring him nearer to the person who wanted to get rid of him.
- [ ] **G31** `S` Let the cardboard Bigfoot be picked up and used again. *Why:* he only falls for each one once, and it is the
  only thing that a group can prepare an ambush with. After the first use the plan is over.
- [ ] **G32** `M` Leave one or two distractions in the forest each match, next to landmarks. *Why:* after three throws there is
  nothing left for the rest of the day. Finding one is a reason to explore and to know the landmarks.
- [ ] **G33** `S` Make the TV louder and say with a caption that he is coming. *Why:* it is the strongest lure in the game and
  the bots used it once. Most people won't find out that it can be turned on.
- [ ] **G34** `S` With the dog as a friend, let it lead to him when it is whistled at. *Why:* the treat now only takes away a
  nuisance. Friends of the dog should win something.

## 8. Bigfoot's life and his dog

- [x] **G35** `M` Give him something to do on his first four walks around the lake: pet the dog, wash his feet, skip a stone.
  *Why:* he spends about 2% of the match on the things worth the most, because his normal day only begins after those walks, and
  by then the bots have almost won. Done in 3.30.
- [ ] **G36** `M` Let players provoke moments: water his plants, leave berries by the machine, put on music at the lake. *Why:*
  dancing and sleeping happen once a day at random. An album that depends on luck frustrates, one that depends on a plan makes
  people come back.
- [ ] **G37** `S` The dog should growl once before it barks, for one second. *Why:* it barks when people are already too close.
  A warning turns it from a punishment into something to react to.
- [ ] **G38** `S` He remembers where he was photographed today, and avoids that place for two hours. *Why:* it breaks the tactic
  of waiting at one place, and makes him look smart.

## 9. The van

- [ ] **G39** `S` Repair in 5 seconds with two people holding, 8 alone. *Why:* eight seconds alone at the safest place of the
  map is only waiting.
- [ ] **G40** `M` He visits the van once in the afternoon if many photos have been delivered, and leaves yogurt on it. *Why:*
  the van is always safe, so the way back has no surprise once people know it.

## 10. The day

- [x] **G41** `S` First batch of sticky yogurt at 9 a.m., and explosive at 5 p.m. *Why:* in 85 matches only 24 sticky and
  explosive yogurts hit someone. Even with G1, the best jokes of the game shouldn't wait until half of the match is over.
  Done in 2.10.
- [ ] **G42** `S` Announce noon, sunset and the last hour with a sound in the whole forest, like a bell or an owl. *Why:* the
  clock jumps in a corner, and someone who hides with the camera at the eye doesn't see it.
- [ ] **G43** `M` Make the night better paid: 1.25 times the points for photos with the flash. *Why:* the flash gives you away
  from 55 m and he throws explosives. A bigger danger without a bigger prize makes people finish by day.

## 11. The finale

- [x] **G44** `S` The van should need 25 to 30 seconds to start, and stop if he hits it. *Why:* it ends after 24 seconds, often
  before he arrives. It should be the moment that everyone remembers. Done in 2.15.
- [ ] **G45** `S` Show the giant yogurt half a second longer before he lets go, with a shadow where it will fall. *Why:* 94% of
  them hit. Being hit is funny when you could have avoided it.
- [ ] **G46** `M` Give the others a job: push the van, hold the door, attract him. Each one makes it start faster. *Why:* one
  person next to the van is enough, and the others only watch.
- [ ] **G47** `S` Bonus points, only for the ranking, for a photo of him while he is berserk. *Why:* the meter is already full,
  so cameras are useless in the best moment for a photo.

## 12. The newspaper

- [ ] **G48** `S` More prizes: most yogurt received, bravest photo, most photos saved for others, most friends made to slip.
  *Why:* only the best photo counts now. Silly prizes give everyone a line to laugh at.
- [ ] **G49** `M` Let each player vote for the photo of the front page. *Why:* the one with most points isn't always the
  funniest, and it makes the group look at everyone's photos together.
- [ ] **G50** `S` After a loss, say how close they were and which photo would have been enough. *Why:* "one photo of his dog was
  missing" makes people play again. A failure without a reason doesn't.

## 13. Progression

- [ ] **G51** `S` Give the first new camera for an album that can be finished in the morning. *Why:* the TV only starts at noon,
  so nobody can unlock the Zoom camera in the matches that end at 9 a.m. The first reward has to come in the first evening.
- [ ] **G52** `S` Say during the match when something in front of them is missing in an album, with a small sticker in the
  viewfinder. *Why:* it connects the next ten seconds with the long goal.
- [ ] **G53** `M` An album for the group, saved on the host's computer, that needs photos from different players. *Why:* all the
  progress is personal. A shared goal brings the same friends back.

## 14. Levels

- [ ] **G54** `S` Give each level an advantage too: in the rain he sleeps more, in the fog he dances without knowing that he is
  seen. *Why:* now the levels only take things away, so the later ones sound like work.
- [ ] **G55** `S` Level 5 is too hard for two: lower it from 2 to 1.7 times the proof. *Why:* of five matches the bots won two
  and ran out of time in two, one of them with faults of the bots that are fixed now. Check it again after G1.

## 15. Playing together, or alone

- [ ] **G56** `M` A gesture to point at something, which the others see with the hand and a small note of paper. *Why:* not
  everyone has a microphone, and he hears the ones who do.
- [ ] **G57** `M` Names that the players write, instead of the color of the sweater. *Why:* "Maria took the photo of the day" is
  a memory. "Yellow photographer" isn't.
- [x] **G58** `S` Alone, give two repairs and make him lose interest sooner. *Why:* there is nobody to distract him, save the
  photos or help, and the same yogurt costs much more. *Since 2027-01-02 repairs have no limit for now, so only the second half is left.*
  Done in 1.17.

## 16. The first match

- [x] **G59** `M` Three handwritten notes in the first match only: take a photo, bring it to the van, crouch. *Why:* nothing
  says that a photo is worth nothing until it is in the van, which is the rule that the whole game stands on. Done in 4.19.
- [ ] **G60** `S` In the first match, he throws to the side once before he hits anyone. *Why:* it teaches the danger with a
  fright instead of a penalty.

## 17. To measure better

- [ ] **G61** `M` Bots that dodge, hide and lose sight of him. *Why:* they know everything and avoid nothing, so they say little
  about how hard the game is for people. Every number above would be worth more.
- [ ] **G62** `S` Save a short summary of each match with people: when the meter filled, hits, photos and what each distraction
  did. *Why:* in the playtests of 2.22 the memories of the players can then be compared with what happened.