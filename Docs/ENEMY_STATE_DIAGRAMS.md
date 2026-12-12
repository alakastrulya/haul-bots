# Enemy AI state diagrams

These diagrams follow [FacilityEnemy.cs](../Assets/Gameplay/FacilityEnemy.cs). Arrows name the events or conditions that trigger a transition. For all five enemies, reaching zero hull drops a soul and removes the enemy. If Stealer is carrying loot, it drops that loot too.

## Old Man

```mermaid
stateDiagram-v2
    [*] --> Wait
    Wait --> Aim: Hear a noise or detect nearby crew
    Aim --> Recover: Aim timer ends / fire at the stored position
    Recover --> Wait: Recovery ends
```

Old Man stays in place. He can aim at dropped loot and monster noises as well as player footsteps. He can also sense a very close player with a clear path.

## Skull

```mermaid
stateDiagram-v2
    [*] --> Patrol
    Patrol --> Pursuit: See a player
    Pursuit --> Pursuit: In melee range and attack ready / deal damage
    Pursuit --> Patrol: Player out of sight and memory expires
```

Skull follows the last known position while its pursuit memory lasts. Melee attacks happen during pursuit.

## Charger

```mermaid
stateDiagram-v2
    [*] --> Patrol
    Patrol --> Pursuit: See a player
    Pursuit --> Patrol: Player out of sight and memory expires
    Pursuit --> Windup: Visible player enters attack range
    Windup --> Charge: Windup ends / rush toward the stored position
    Charge --> Recover: Hit a player / deal damage
    Charge --> Recover: Route blocked or charge timer expires
    Recover --> Patrol: Recovery ends
```

## Banger

```mermaid
stateDiagram-v2
    state "Pursuit with fuse active" as Fused
    [*] --> Patrol
    Patrol --> Fused: See a player / start the fuse
    Fused --> Fused: Lose sight / follow last known position
    Fused --> Explode: Fuse reaches zero
    Explode --> [*]: Apply blast and remove Banger
```

The fuse keeps counting down after Banger loses sight. The blast can hit crew and other monsters, and solid cover can block it.

## Stealer

```mermaid
stateDiagram-v2
    [*] --> Patrol
    Patrol --> Pursuit: See a player holding stealable loot
    Pursuit --> Patrol: No eligible target detected and memory expires
    Pursuit --> Steal: Close enough and loot successfully taken
    Steal --> Escape: Pickup animation ends
    Escape --> Recover: Reach home or escape timer ends / drop loot
    Escape --> Recover: Loot is missing
    Recover --> Patrol: Recovery ends
```

Stealer targets an item held by one player. The cargo cart is excluded.
