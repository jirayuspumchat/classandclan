# Student group icons

Current UI uses native Emoji for both square grids, replacing generated image references. Student groups: 🤓 😜 ⚽ 🎨 📣 🙂. School issues: 🧹 🛡️ 🎉 📚 🕊️ 🍱. Both grids share the same compact − / value / + controls and color palette. Group budget remains 10 with minimum 0; issue budget remains 15 with levels 1–5. Unity validation passed all seven checks for Emoji count and point boundaries/reallocation (`unity/build/emoji-grid-checks.log`). Previews: [groups](images/student-group-emoji-grid.png), [issues](images/school-issue-emoji-grid.png). Imagegen assets and prompts below are retained as previous artwork only.

Generated with built-in Imagegen, transparent PNGs. Runtime importer caps each texture at 256 px. Six category colors and 3 × 2 grid; shared maximum 10 points.

Assets: `unity/Assets/Resources/UI/StudentGroups/{nerd,troll,jock,artist,activist,ordinary}.png`.

Compact revision: cards track their measured width for a 1:1 aspect ratio; controls are 26 × 26 px with 14 px symbols. Icons shrink within the square while names and controls retain their space. Visually verified in Unity at 390 × 844: [square grid preview](images/student-group-grid-square.png).

Verified in isolated Unity 6000.6.3f1 project: six icons loaded, 3 × 2 layout, zero disables minus, ten points disables every plus, no overflow or negative points, and reallocation between categories. All nine checks passed. Preview: [student-group-grid.png](images/student-group-grid.png). Validation log: `unity/build/student-grid-validation.log`. The validation Editor also logged an existing Unity Search indexing exception, outside the UI checks.

Final prompts:

- nerd.png: Use case: stylized-concept. Asset type: school student group UI icon for mobile game. Single centered icon: round eyeglasses resting on two stacked textbooks, small sparkle. Polished playful rounded 3D clay illustration, soft studio lighting, chunky clear silhouette, royal blue accent palette. Occupy 80 percent of square canvas, generous edge padding. Transparent background. No text, no letters, no watermark, no border, no tile background. Friendly school game aesthetic.

- troll.png: Use case: stylized-concept. Asset type: school student group UI icon for mobile game. Single centered icon: mischievous smiling face with a wink, playful lightning bolt. Polished playful rounded 3D clay illustration, soft studio lighting, chunky clear silhouette, orange accent palette. Occupy 80 percent of square canvas, generous edge padding. Transparent background. No text, no letters, no watermark, no border, no tile background. Friendly school game aesthetic.

- jock.png: Use case: stylized-concept. Asset type: school student group UI icon for mobile game. Single centered icon: soccer ball and small golden sports trophy. Polished playful rounded 3D clay illustration, soft studio lighting, chunky clear silhouette, emerald green accent palette. Occupy 80 percent of square canvas, generous edge padding. Transparent background. No text, no letters, no watermark, no border, no tile background. Friendly school game aesthetic.

- artist.png: Use case: stylized-concept. Asset type: school student group UI icon for mobile game. Single centered icon: wooden paint palette with colorful paint dabs and a paintbrush. Polished playful rounded 3D clay illustration, soft studio lighting, chunky clear silhouette, purple accent palette. Occupy 80 percent of square canvas, generous edge padding. Transparent background. No text, no letters, no watermark, no border, no tile background. Friendly school game aesthetic.

- activist.png: Use case: stylized-concept. Asset type: school student group UI icon for mobile game. Single centered icon: friendly megaphone and small star, student club activities. Polished playful rounded 3D clay illustration, soft studio lighting, chunky clear silhouette, rose pink accent palette. Occupy 80 percent of square canvas, generous edge padding. Transparent background. No text, no letters, no watermark, no border, no tile background. Friendly school game aesthetic.

- ordinary.png: Use case: stylized-concept. Asset type: school student group UI icon for mobile game. Single centered icon: simple friendly smiling student face above a white school shirt collar. Polished playful rounded 3D clay illustration, soft studio lighting, chunky clear silhouette, teal accent palette. Occupy 80 percent of square canvas, generous edge padding. Transparent background. No text, no letters, no watermark, no border, no tile background. Friendly school game aesthetic.
