# Facility room art

FacilityTest uses a sprite atlas at 64 pixels per Unity unit with point filtering. The floor, masonry and rugs share the atlas with 25 furniture and wall props.

| Sprite | In-game use | Size |
|---|---|---|
| FacilityFloor | Repeated across every room, including the truck | 192 x 192 px, 3 x 3 world units. Each checker square matches one 1.5-unit layout cell. |
| FacilityBrick | Repeated along solid wall runs | 96 x 96 px, 1.5 x 1.5 world units |
| FacilityRug | Theme accent in non-truck rooms | 230 x 179 px, approximately 3.59 x 2.80 world units |
| Furniture and wall props | Selected by room theme | Used at their imported pixel size divided by 64 |

The atlas is at Assets/Resources/Art/FacilityProps.png. FacilityRooms places and renders the art. FacilityLayout and FacilityDifficulty define the grid, doors, pits, obstacle cells and floor progression. The rectangular furniture colliders use the layout cell size, independently of the sprite silhouette. Wall and corner accents are decorative. The single FloorTiles.png sprite in PlayerModule is separate from the FacilityTest floor tiles.

For the handoff to Nurym, check that the active level template is FacilityTest and that new layouts continue to place doors on room boundaries. The shared scale assumes a layout cell is 1.5 world units.
