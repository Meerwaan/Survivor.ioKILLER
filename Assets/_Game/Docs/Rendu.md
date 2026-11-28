# Rendu : netteté et finition (passe beauté du 27 novembre 2026)

Demande du propriétaire : « c'est pixelisé, faut que ce soit net, qu'on voie que c'est travaillé » — pour le solo
ET le live (mêmes assets). Ce fichier liste les causes trouvées, ce qui a été changé et les règles à garder.

## Ce qui rendait l'image « pixelisée »

| Cause | Correction |
|---|---|
| Aucun anti-aliasing (MSAA désactivé sur PC et mobile) : escaliers sur chaque bord, couteaux, anneaux | MSAA 4x dans `Assets/Settings/PC_RPAsset` et `Mobile_RPAsset` |
| Rendu iPhone à 80 % de la résolution, agrandi ensuite | `Mobile_RPAsset` render scale 1.0 |
| Texture palette `T_Palette.png` : taches en blocs de 8 px (np.kron) ; sur un gros modèle (le Patron) chaque bloc devenait un carré visible | `Tools/Blender/cordon_kit.py` `build_palette_image` : bruit flouté (gaussien), taches à 30 % ; reconstruire avec `blender --background --factory-startup --python Tools/Blender/build_palette.py` |
| Chaque facette prend une fenêtre au hasard dans sa couleur : les taches fortes faisaient une mosaïque | même correction (taches faibles) ; la saleté vient de l'AO cuite dans les couleurs de sommets |
| Personnages en facettes plates (low-poly flat shading) | `Editor/CordonArtImporter.cs` : Characters = normales recalculées, lissage 65° (garde les arêtes vives des cols, bottes, lames) |
| Grain de film (0.16 solo, 0.06 live) : à l'écran réduit ou dans le flux TikTok il devient du bruit | grain coupé (builder `CordonPostProfile` + `LiveStage.BuildGrade`) |
| Palette filtrée en bilinéaire | trilinéaire + anisotrope 4 |

Astuce éditeur : la vue Game affichée à 35 % (fenêtre petite, résolution 1080x1920) sous-échantillonne sans lissage et
« pixelise » toujours un peu. Pour juger : agrandir la vue Game, ou regarder les captures 1080x1920 / le SURVIS.exe.

## Ce qui donne l'aspect « travaillé »

- **Shader `Cordon/Character`** (`Art/Shaders/CordonCharacter.shader`)
  - lit maintenant les lumières additionnelles (spots du plateau live, lampadaires, lumière du héros) — avant, seuls le
    soleil et l'ambiance éclairaient les modèles ;
  - « top light » (`_TopLight`) : épaules et têtes plus claires vues du dessus, dessous plus sombres → volumes lisibles ;
  - **contour fin** (passe `Outline`, LightMode `SRPDefaultUnlit`) : 1,5 px à 1080p, constant à l'écran, couleur = palette
    assombrie, teinté par `_Glow` (les élites ont un contour ambré). Il détache chaque silhouette de la foule.
- **Règle du contour** : personnages, armes, objets ramassables = contour. Décor = **jamais** (sur les débris il dessine des
  éclats noirs). Le décor utilise `Art/Materials/M_CordonDecor` (passe désactivée par
  `Material.SetShaderPassEnabled("SRPDefaultUnlit", false)`, helper `PrototypeBuilder.NoOutline`), ainsi que `M_CordonWet`
  et `M_CordonBackdrop`. Le plateau live lit `M_CordonDecor` via `Resources/Live/LiveSetArt.asset`.
- **Décor solo redressé** : le builder copiait le mesh de `Decor_Ostrov.fbx` sans la rotation de 90° de son nœud (export
  Blender Z-up) → toute la rue (voitures, lampadaires, abribus, murs, arbres, flaques) était couchée sur le dos et à moitié
  sous le sol, alors que les colliders étaient debout. Les prefabs `Prefabs/Decor/*` ont maintenant un enfant `Mesh` avec la
  rotation du nœud ; `BuildDecor` fait pareil.
- **Lumières** : chaque lampadaire a un spot LED froid (`PrototypeBuilder.AddStreetLight`, pas d'ombre) ; le héros porte une
  lumière douce au-dessus de lui (`Hero Light`, éteinte avec lui en mode live). Plateau live : key 420, rims 130 (les
  candidats sont enfin éclairés par le plateau).
- **Étalonnage solo** (`Settings/PostFX_Cordon`) : exposition 0.62, contraste 20, saturation -6 (au lieu de -18 : moins
  de voile gris), ACES, bloom seuil 1.15, vignette.
- **Live** : halos de puissance des candidats réduits (intensité 0.2, taille 1.4 + 0.08/palier) — 24 grands disques
  additifs se mélangeaient en « soupe » de couleurs.

## Captures

`Captures/beaute/` : avant (`avant_etat_actuel.png`) et après (solo `solo_apres_*.png`, live `live_*`), gros plans du Patron
(`boss_close_1` → `boss_close_3`).

## Reste à faire (pistes)

- ~~Le **Patron** utilise encore le corps du Boucher~~ : fait le 27 novembre, il a son propre modèle (Konrad Vell en costume
  et exosquelette REGEN, voir `ModeLive.md` 16.6). Le Boucher reste le boss du solo.
- Les motifs « par facette » voulus dans certains modèles (hachoir du Boucher, excroissances d'ambre) restent en damier :
  à refaire dans leurs scripts Blender (veines continues plutôt que triangles alternés).
