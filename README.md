# IXIHUB

Un optimiseur Windows simple, gratuit et en français. Un seul fichier, rien à installer.

**Nouveau en 3.3** : des fonds d'écran animés, avec 23 photos 4K et 18 animations. Ils dansent sur ta musique, réagissent à ta souris et peuvent suivre l'heure du jour.

![Page Écran et carte graphique](captures/ecran.png)

## Télécharger

Prends `IXIHUB.exe` dans la page **Releases**, à droite, puis double-clique dessus.

> Windows peut afficher « Windows a protégé votre ordinateur », car l'appli n'est pas signée. Le code complet est ici : tu peux le lire et compiler IXIHUB toi-même (voir plus bas).

Testé sur un seul PC, sous Windows 11 64 bits.

## Ce que fait IXIHUB

**Jeux**
- **Session de jeu** : ferme les applis choisies et prépare le PC, puis remet tout comme avant. Elle peut démarrer toute seule quand tu lances un jeu.
- **Profils par jeu** : chaque jeu peut avoir ses applis à fermer et sa fréquence d'écran, remise comme avant à la fin.
- **Test de FPS** : moyenne, pires moments et saccades pendant que tu joues, puis comparaison avec le test d'avant. Il est bloqué avec les jeux Riot (Valorant, League of Legends), à cause de leur anti-triche.
- **Latence** : règle et mesure le minuteur de Windows.
- **Écran et carte graphique** : fréquence de l'écran et options de Windows pour les jeux. La température en direct marche avec les cartes NVIDIA seulement.
- **Discord** : mémoire utilisée, relance, cache et accélération matérielle.

**Fonds d'écran animés**
- **23 photos 4K** où l'eau, les nuages, la lave ou les étoiles bougent doucement, et **18 animations** calculées en direct. Tout est dans l'appli, sans téléchargement.
- **Tes fichiers** : image, GIF ou vidéo de ton PC.
- **Ils dansent sur ta musique** et **ondulent sous ta souris**, comme de l'eau.
- **« Selon l'heure »** : une photo d'aube, de jour, de soir ou de nuit, qui change toute seule.
- **Un fond par écran**, ajusté à la taille de chacun.
- **Léger** : pause pendant un jeu en plein écran, quand une fenêtre cache le fond et sur batterie. La mémoire est rendue quand le fond reste caché.
- Ton fond d'écran Windows n'est pas modifié : il revient quand tu éteins.

**Windows**
- **Optimiser** et **Personnaliser** : des réglages expliqués, tous annulables.
- **Gestionnaire de démarrage** et **Tâches planifiées** : avec un signalement des tâches suspectes.

- **Santé du PC** : plantages, écrans bleus, arrêts brutaux et état du disque des 30 derniers jours, avec une piste quand il y en a une.

**Internet**
- **Connexion** : débit, ping, comparaison des DNS et vérification de la carte réseau.
- **Surveillance** : note chaque coupure, sa durée et son origine (câble, box ou opérateur).

**Nettoyage**
- Nettoyage du disque, gros fichiers, mémoire et applis préinstallées.

**Sécurité** : vérifie les protections de Windows et les traces d'infection courantes. Cela ne remplace pas un antivirus.

**Paramètres**
- **Mises à jour** : IXIHUB regarde ici s'il existe une nouvelle version et propose de l'installer. Le fichier est vérifié (empreinte SHA-256 et numéro de version) avant de remplacer l'ancien.
- **Icône près de l'horloge** : température de la carte graphique, état d'Internet et session de jeu, sans ouvrir IXIHUB.
- **Raccourci Ctrl+Alt+J** : démarre ou termine la session de jeu.
- **Couleurs** : vert, rouge potion, violet ou bleu.

**Overlay Discord**
- **Qui parle**, par-dessus tes jeux, sur un fond transparent que la souris traverse. Le chat d'un salon peut s'afficher aussi.
- **En liste ou en rangée** : les avatars l'un sous l'autre, ou côte à côte avec le pseudo dessous. Position au choix, dont « Haut milieu » et « Bas milieu ».
- **Avatars à ton goût** : rond, arrondi ou carré, trois tailles, et 5 animations quand quelqu'un parle. Ceux qui ne parlent pas peuvent être assombris.
- **Photos et pseudos perso** : remplace la photo ou le pseudo de quelqu'un, seulement chez toi. Les gens du salon apparaissent dans la page : un clic suffit.
- **Salons favoris** : passe de l'un à l'autre en un clic, ou avec **Ctrl+Alt+S** en jeu.
- **Mes styles** : garde tes apparences préférées et change en un clic.
- **Pour OBS** : un clic copie le lien et le style pour afficher le même overlay dans ton stream.
- **Ctrl+Alt+O** l'affiche ou le cache, **Ctrl+Alt+P** le place à la souris.

L'overlay utilise **StreamKit**, l'outil officiel de Discord, affiché avec WebView2 (le moteur web de Microsoft, déjà présent sur Windows 11). Il suit un salon précis : colle son lien dans la page « Overlay Discord ». IXIHUB ne lit jamais ton compte ni ton mot de passe Discord ; la première fois, Discord te demande d'autoriser StreamKit.

![Page Nettoyage du disque](captures/nettoyage.png)

## À savoir avant de l'utiliser

- IXIHUB démarre sans droits administrateur. Windows te demande ton accord quand un réglage en a besoin.
- Le test de FPS lit les mesures de Windows, sans toucher au jeu. Windows peut demander ton accord. Aucun éditeur d'anti-triche ne garantit ce genre d'outil : dans le doute, ne le lance pas en partie classée.
- Les réglages gardent ta valeur d'origine : « Tout annuler », dans la page Optimiser, la remet.
- IXIHUB ne coupe ni l'antivirus ni les mises à jour de sécurité.
- Les gains dépendent du PC. Aucun réglage ne promet « +50 FPS ».
- IXIHUB n'envoie aucune donnée sur toi. Le diagnostic et la surveillance contactent des serveurs publics (Cloudflare, Google, Quad9, OVH, Hetzner, Microsoft) pour mesurer la connexion. La recherche de mise à jour contacte GitHub ; elle se coupe dans Paramètres. L'overlay affiche seulement des pages de streamkit.discord.com.

**Pour le supprimer** : coupe « Session automatique », « Surveiller la connexion », « Minuteur précis », « Icône près de l'horloge », les fonds animés et l'overlay Discord s'ils sont actifs, annule les réglages que tu ne veux pas garder, puis supprime `IXIHUB.exe`.

## Compiler soi-même

Aucun logiciel à installer : le compilateur est déjà dans Windows. Télécharge le code, puis lance dans son dossier. Le premier script télécharge le kit WebView2 de Microsoft depuis nuget.org, le deuxième télécharge PresentMon depuis la page GitHub d'Intel. Les deux vérifient la signature. Le dernier compile.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File recuperer-webview2.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File recuperer-presentmon.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File compiler.ps1
```

## Crédits

Idée, style et choix des fonctions : **Lucas A.** (30 %). Écriture du code : **Claude**, l'IA d'Anthropic (70 %).

Inspirations : optimizerDuck, RAMMap, SetTimerResolution et MeasureSleep. Aucun code de ces logiciels n'est inclus.

Inclus dans IXIHUB : **PresentMon** d'Intel (licence MIT, texte dans `src/PresentMon-LICENCE.txt`) pour le test de FPS, et **WebView2** de Microsoft pour l'overlay.

Photos des fonds d'écran : libres de droits (CC0 ou domaine public), trouvées sur Wikimedia Commons. Les auteurs et les liens sont dans `src/fonds/fonds.txt`.

Contact sur Discord : `ixi9545`
