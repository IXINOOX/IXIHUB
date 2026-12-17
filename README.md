# IXIHUB

Un optimiseur Windows simple, gratuit et en français. Un seul fichier, rien à installer.

![Page Écran et carte graphique](captures/ecran.png)

## Télécharger

Prends `IXIHUB.exe` dans la page **Releases**, à droite, puis double-clique dessus.

> Windows peut afficher « Windows a protégé votre ordinateur », car l'appli n'est pas signée. Le code complet est ici : tu peux le lire et compiler IXIHUB toi-même (voir plus bas).

Testé sur un seul PC, sous Windows 11 64 bits.

## Ce que fait IXIHUB

**Jeux**
- **Session de jeu** : ferme les applis choisies et prépare le PC, puis remet tout comme avant. Elle peut démarrer toute seule quand tu lances un jeu.
- **Latence** : règle et mesure le minuteur de Windows.
- **Écran et carte graphique** : fréquence de l'écran et options de Windows pour les jeux. La température en direct marche avec les cartes NVIDIA seulement.
- **Discord** : mémoire utilisée, relance, cache et accélération matérielle.

**Windows**
- **Optimiser** et **Personnaliser** : des réglages expliqués, tous annulables.
- **Gestionnaire de démarrage** et **Tâches planifiées** : avec un signalement des tâches suspectes.

**Internet**
- **Connexion** : débit, ping, comparaison des DNS et vérification de la carte réseau.
- **Surveillance** : note chaque coupure, sa durée et son origine (câble, box ou opérateur).

**Nettoyage**
- Nettoyage du disque, gros fichiers, mémoire et applis préinstallées.

**Sécurité** : vérifie les protections de Windows et les traces d'infection courantes. Cela ne remplace pas un antivirus.

**Paramètres** (nouveau en 3.0)
- **Mises à jour** : IXIHUB regarde ici s'il existe une nouvelle version et propose de l'installer. Le fichier est vérifié (empreinte SHA-256 et numéro de version) avant de remplacer l'ancien.
- **Icône près de l'horloge** : température de la carte graphique, état d'Internet et session de jeu, sans ouvrir IXIHUB.
- **Raccourci Ctrl+Alt+J** : démarre ou termine la session de jeu.
- **Couleurs** : vert, rouge potion, violet ou bleu.

![Page Surveillance](captures/surveillance.png)

## À savoir avant de l'utiliser

- IXIHUB démarre sans droits administrateur. Windows te demande ton accord quand un réglage en a besoin.
- Les réglages gardent ta valeur d'origine : « Tout annuler », dans la page Optimiser, la remet.
- IXIHUB ne coupe ni l'antivirus ni les mises à jour de sécurité.
- Les gains dépendent du PC. Aucun réglage ne promet « +50 FPS ».
- IXIHUB n'envoie aucune donnée sur toi. Le diagnostic et la surveillance contactent des serveurs publics (Cloudflare, Google, Quad9, OVH, Hetzner, Microsoft) pour mesurer la connexion. La recherche de mise à jour contacte GitHub ; elle se coupe dans Paramètres.

**Pour le supprimer** : coupe « Session automatique », « Surveiller la connexion », « Garder le minuteur précis » et « Icône près de l'horloge » s'ils sont actifs, annule les réglages que tu ne veux pas garder, puis supprime `IXIHUB.exe`.

## Compiler soi-même

Aucun logiciel à installer : le compilateur est déjà dans Windows. Télécharge le code, puis lance dans son dossier :

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File compiler.ps1
```

## Crédits

Idée, style et choix des fonctions : **Lucas A.** (30 %). Écriture du code : **Claude**, l'IA d'Anthropic (70 %).

Inspirations : optimizerDuck, RAMMap, SetTimerResolution et MeasureSleep. Aucun code de ces logiciels n'est inclus.

Contact sur Discord : `ixi9545`
