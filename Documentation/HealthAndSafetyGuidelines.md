# 健康與安全指南

設計混合實境體驗時，請從健康與安全角度評估內容，讓使用者能舒適且安全地體驗。使用此範例專案或任何 Presence Platform 功能設計與開發應用程式前，請先閱讀[混合實境健康與安全指南](https://developer.oculus.com/resources/mr-health-safety-guideline/)。

## 避免不當遮蔽

不當遮蔽是指虛擬內容未能配合使用者實際環境中的物理空間，可能讓使用者誤判可行動的空間。

- 請參閱[虛擬內容的遮蔽](https://developers.meta.com/horizon/resources/mr-health-depth#occlusion-with-virtual-content)。
- 請確保使用者已完成 Space Setup，並授予 [Spatial Data 權限](https://developers.meta.com/horizon/documentation/unity/unity-spatial-data-perm/)，以便內容放置、網格碰撞及空中導航能正確處理遮蔽。

## 使用半透明內容

半透明內容可讓使用者更清楚看見實際空間，也能減少未納入掃描網格的物件或人員被虛擬內容遮住的情況。

- 空間資料不會包含使用者生活空間中的動態元素（例如掃描後被移動的椅子，或在空間中走動的人或寵物）。
- 未掃描到的動態物件可能會被虛擬內容遮蔽，讓使用者沉浸於混合實境體驗時更難察覺並避開這些危險。

## 個人空間指南

請尊重使用者的個人空間。避免讓虛擬內容穿過使用者身體或靠近臉部。當內容進入個人空間時，使用者可能會感到心理或視覺上的不適，也可能為了避開虛擬內容而採取動作，增加受傷或造成物品損壞的風險。

- [PersonalBubble.cs](../Assets/Phanto/Player/PersonalBubble.cs) 示範如何將「個人安全區」設為導航網格的一部分。將此指令碼加入玩家的相機支架，可避免 Phanto 靠得太近。
- 可調整「個人安全區」的範圍，為使用者保留更多空間。虛擬內容靠近使用者的速度越快，可能就越需要擴大安全區範圍。