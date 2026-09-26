# A piece's menu position is its place in the pieces list

Until 3.2 the pieces of an outfit showed in the menu in hierarchy order, so the menu matched what the creator
saw under the outfit root, and the order of `WardrobeEntry.pieces` was ignored. Creators want to choose the
order themselves: the veil and the dress first, the anklet last.

## Decision

`WardrobeEntry.pieces` is the menu order. The pieces tab shows that list and lets it be dragged; new pieces are
appended. `WardrobeModel` emits pieces in list order and counts a target listed twice once.

The existing lists in the MiyoYugi project were put into hierarchy order once before the change, so no menu
moved: the resolved pieces of every avatar in the Shinano scene were identical before and after.

## Why

Reordering the outfit's children in the hierarchy instead would have kept hierarchy order meaningful, but
outfits are usually prefab instances, whose children Unity does not let you reorder, and it would change the
outfit to arrange a menu. The list already existed and is ours; its order is presentation only, like the
entries list, so no parameter or saved selection depends on it.
