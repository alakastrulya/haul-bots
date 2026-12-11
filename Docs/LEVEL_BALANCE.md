# Facility level balance

Level design and generation by Seitkazy Nurym.

[FacilityDifficulty.asset](../Assets/Gameplay/FacilityDifficulty.asset) is assigned in [FacilityTest.unity](../Assets/Scenes/FacilityTest.unity). Open the asset in the Unity Inspector to tune the starting and maximum grid, expansion interval, extra-door chance, pit start and placement interval, enemy count and unlock floors, and deterministic seed step. The [EnemyStats assets](../Assets/Gameplay/EnemyStats) control the base stats for each monster.

## Balance table

The room totals include the truck. Enemy counts exclude the truck and are capped by the number of other rooms. Chase speed is expressed as a multiplier of each monster's base stat.

| Floor | Seed | Grid | Rooms | Enemies | First appearance | Pits | Enemy hull | Chase multiplier |
| ---: | ---: | --- | ---: | ---: | --- | ---: | ---: | ---: |
| 1 | 4218 | 2 × 2 | 4 | 1 | Skull | 0 | 60 | ×1.000 |
| 2 | 12137 | 2 × 2 | 4 | 2 | Stealer | 0 | 64 | ×1.035 |
| 3 | 20056 | 3 × 2 | 6 | 3 | Old Man | 4 | 68 | ×1.070 |
| 4 | 27975 | 3 × 2 | 6 | 4 | Charger | 4 | 72 | ×1.105 |
| 5 | 35894 | 3 × 3 | 9 | 5 | Banger | 6 | 76 | ×1.140 |

The default adds one enemy, 4 hull, and 3.5 percentage points of chase speed per floor. The grid expands every two floors, alternating columns and rows until it reaches 7 × 6. Layout size, enemy count, and chase speed cap at 42 rooms, 24 enemies, and ×1.45 respectively. Floors continue indefinitely, with enemy hull still increasing past those caps.

## Level overview

These diagrams use the scene's default starting seed, 4218. Each box is a room. Lines show open doors. `T` is the truck, `.` is a room with no enemy spawn, `S` is Skull, `L` is Stealer, `O` is Old Man, and `^` marks a room with a pit. Enemy letters show starting positions.

### Floor 1 · Learn the escape route

```text
[ . ]--[ . ]
  |      |
[ T ]--[ S ]
```

The four rooms form a loop. Players can learn to evade a single Skull and return to the truck through either doorway.

### Floor 2 · Protect carried loot

```text
[ L ]--[ S ]
  |      |
[ T ]--[ . ]
```

The grid stays compact while the second enemy adds pressure. Stealer can take held loot, so the crew has a reason to plan when to carry items past it.

### Floor 3 · Navigate pits and manage noise

```text
[ L^]--[ . ]--[ .^]
  |      |      |
[ T ]--[ S^]--[ O^]
```

The extra column adds two rooms. Four rooms contain a pit, and Old Man can react to noise. The outer loop stays open so the crew has an alternate route to the truck.

## Verification

Ran the production layout and difficulty code against values from the checked-in assets. Every room center was reachable from the truck on floors 1–40 at the default seed sequence. Room and enemy counts never decreased across that run. Separate checks changed the seed step, enemy count growth, and pit interval and confirmed that each setting changed the generator output.
