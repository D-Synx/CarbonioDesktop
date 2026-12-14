# Carbonio Desktop 0.5.0-preview.12

Prototype Windows. Le contrôle avant envoi signale les destinataires hors du domaine du compte et de ses sous-domaines, les mentions de pièces jointes oubliées, les objets vides et les champs de modèle comme `{{salle}}`. Il se fonde sur les adresses saisies et ne consulte pas les membres des listes.

Client Windows x64 pour la messagerie Carbonio avec une interface web embarquée. La connexion passe par le service mobile Carbonio. L’interface de messagerie intégrée utilise une présentation inspirée de Carbonio, avec des dossiers, une liste de messages et un volet de lecture.

## Apparence de la messagerie régionale

Les six captures HTML pointent vers le shell 14.0.1 (révision `319170315ffad8e3f541f10bb20319085f5ce014`) et le module mails (révision `21dee67ff718b1a4c8eff80a1e4f3633d37da201`). Les feuilles liées `style.d2502157.css` et `54.css` ont été examinées séparément des styles du calendrier. Le premier fichier déclare Roboto. Les quatre graisses latines livrées correspondent octet pour octet aux fichiers WOFF2 servis par la Région. La licence accompagne les polices dans `Theme/Roboto-LICENSE.txt`.

La palette claire, ses états de survol, de focus et de sélection, ainsi que les couleurs d’avatars sont consignés dans `Theme/mail.css`. Le shell déclare Carbonio Design System 12.0.0. La configuration publique régionale consultée le 9 décembre 2026 désactive le mode sombre et indique les logos de l’instance. Le bandeau affiche le symbole Carbonio seul et la mention « UI Windows » suivie de la version de l’application.

Le bandeau gris mesure 3,75 rem, les en-têtes de dossier et de lecture 3 rem, les lignes de messages 4 rem et les avatars 2,625 rem. Le volet dossiers s’adapte à la largeur disponible. L’éditeur, les contrôles de session et la pagination sont propres au client Windows. La copie privée des pages ne fait pas partie des sources.

Références : [shell déployé](https://github.com/zextras/carbonio-shell-ui/tree/319170315ffad8e3f541f10bb20319085f5ce014), [module mails déployé](https://github.com/zextras/carbonio-mails-ui/tree/21dee67ff718b1a4c8eff80a1e4f3633d37da201), [bibliothèque de composants](https://www.npmjs.com/package/@zextras/carbonio-design-system/v/12.0.0).

## Ressources vérifiées dans la capture Save All Resources

La version 0.3.5 embarque les 28 fichiers Roboto WOFF2 de la capture. Les quatre graisses couvrent sept sous-ensembles de caractères. WebView2 choisit les fichiers par plage Unicode. La barre de rédaction utilise la feuille Oxide correspondant à TinyMCE 6.8.6 et les pictogrammes des quatre commandes disponibles.

La fenêtre adopte le favicon régional après association au serveur de la Région. Lorsqu’un message de cette instance référence le logo clair, `mail_logo24v3.jpg` ou `mail_trait24v3.png` dans le répertoire régional `/static/custom/`, le lecteur utilise les octets embarqués. L’auteur du message garde la maîtrise de sa signature. Le lecteur charge aussi les adresses exactes des images enregistrées dans les signatures du compte. Les autres images HTTPS distantes restent soumises au bouton de chargement.

## Utilisation

1. Lance `CarbonioDesktop-0.5.0-preview.12.exe` sur un poste Windows 11 x64 équipé du runtime Microsoft Edge WebView2.
2. Choisis **Connexion par QR**, colle le texte du QR ou sélectionne une image PNG, JPEG ou BMP. Vérifie le serveur et le compte affichés, puis confirme. Si le serveur l’exige, saisis aussi le code de validation en deux étapes.
3. Depuis la messagerie, ouvre tes dossiers et messages, recherche, rédige ou réponds. Tu peux aussi marquer un message comme lu ou non lu, le déplacer ou le mettre à la corbeille.

Sur le compte régional, **Boîte de réception** regroupe les messages directs de la réception et du dossier **Comments** situé à la racine ou directement dans la réception. Ses sous-dossiers restent accessibles sous **Boîte de réception**, avec leurs noms et leur hiérarchie. Cette présentation est locale au client Windows.

Le bouton **Filtres** dans le bandeau du dossier combine les critères Non lus, Marqués, Importants et Avec pièce jointe. Le tri par date, correspondant ou objet et les filtres portent sur tout le dossier. Les choix sont conservés par dossier pendant la session. En bas de la liste, la plage affichée accompagne les commandes Page précédente, Actualiser et Page suivante.

Fais glisser la séparation entre les dossiers et la liste des messages, ou celle entre la liste et la lecture. En rédaction, tu peux aussi ajuster la séparation entre les dossiers et l’éditeur. Les proportions sont mémorisées sur ce poste pour chaque vue. Un double-clic sur une séparation rétablit les largeurs par défaut de la vue. Au clavier, utilise Tab puis les flèches gauche et droite.

Windows chiffre les cookies et la clé mobile du QR avec DPAPI pour le compte Windows courant. Après expiration des cookies, le client utilise la clé mémorisée pour ouvrir une nouvelle session, au démarrage ou à la reprise d’activité. Carbonio peut demander son second facteur. Une panne réseau conserve la clé. **Déconnexion** efface cookies et clé sur ce poste. Une installation mise à jour doit importer le QR une première fois pour mémoriser sa clé.

## Lecture et rédaction HTML

Les sept extraits supplémentaires montrent le volet de lecture avec l’expéditeur, la date et les destinataires, ainsi que l’éditeur du webmail. Le client demande maintenant le corps HTML à Carbonio et utilise la version texte lorsqu’elle est nécessaire. Le thème du message est isolé de celui de la fenêtre. La lecture prend en charge les cellules fusionnées, les marges, les couleurs, les titres, les citations, les liens HTTP(S) et les styles de classes courants. Les liens web s’ouvrent dans le navigateur Windows.

Les images PNG, JPEG, GIF, WebP, BMP et AVIF intégrées sont prises en charge. Pour les images référencées par identifiant de contenu (CID), le serveur doit autoriser la lecture de la partie MIME avec la session existante. Le lecteur associe également les images au numéro de partie ou au champ MIME Content-Location. Les téléchargements d’images du compte acceptent jusqu’à 12 Mio par image et vérifient le format reçu. Le bouton **Afficher les images externes de ce message** charge les images HTTPS distantes pour cette lecture. Les scripts et les feuilles de style distantes des messages sont écartés. Les très grandes images, certains styles Outlook et les ressources distantes indisponibles peuvent donner un rendu différent du webmail.

## Destinataires, rédaction et signatures

Dans **Nouveau message**, saisis au moins deux caractères dans **À**, **Cc** ou **Cci**. Carbonio interroge les contacts et l’annuaire global de la session. Choisis une proposition à la souris ou avec les flèches et Entrée. Les adresses saisies à la main peuvent être séparées par une virgule ou un point-virgule. Le client accepte jusqu’à 30 destinataires distincts.

**Options → Listes de diffusion** recharge les listes dont le compte est membre ou propriétaire. Clique sur une liste pour l’ajouter aux destinataires. **Options → Messagerie** recharge les dossiers et les messages depuis le serveur.

La rédaction propose titres, citation, listes, alignement, couleur, liens, gras, italique et soulignement. **Joindre un fichier** accepte une sélection multiple. Les fichiers sont transférés avec la session du compte lors de l’enregistrement ou de l’envoi. **Enregistrer le brouillon** conserve le message sur le serveur et ferme la rédaction. Pour le reprendre, ouvre le message dans **Brouillons** puis choisis **Reprendre le brouillon**. Les brouillons tronqués, programmés ou contenant des parties intégrées non prises en charge s’ouvrent en lecture. **Répondre à tous** reprend l’expéditeur et les destinataires visibles.

Dans **Options → Signatures**, sélectionne une signature existante ou **Créer une signature…**. Le contenu peut être saisi en texte, avec la barre de mise en forme ou en HTML, puis enregistré sur le compte. Les sélecteurs **Nouveaux messages** et **Réponses** définissent deux choix indépendants pour l’adresse principale. Dans un message, le sélecteur **Signature** remplace ou retire la signature. Les aperçus de rédaction et de réglage affichent les images de signature. Les logos régionaux connus utilisent les ressources embarquées. Les images du porte-documents Carbonio utilisent la session du compte et les images HTTPS externes se chargent depuis leur adresse. À l’envoi, le client joint les logos régionaux, les images du porte-documents et les images encodées dans le HTML. La signature les référence par leur identifiant de contenu (CID). Les images hébergées sur un site externe conservent leur adresse HTTPS.

Si l’interface ne peut pas démarrer, le programme affiche une erreur de chargement dans sa fenêtre. **Réessayer** relance le composant web embarqué.

## Priorité locale des mails

Dans un message ouvert, **Autres actions → Évaluer la priorité** propose une catégorie à partir de l’objet et d’un extrait du texte. Le calcul se fait sur ce PC. Avec le modèle intégré, quelques formulations françaises explicites (échéance immédiate, demande pour la semaine prochaine ou absence de réponse attendue) donnent une suggestion instantanée. Les autres messages passent par le modèle. La suggestion est indicative et ne déplace aucun mail.

SmolLM2‑135M‑Instruct (Hugging Face, Apache 2.0), quantifié en GGUF Q4_K_M par bartowski, est inclus avec wllama 2.3.7 (MIT). Dans **Options → IA locale**, colle le lien Hugging Face d’un fichier GGUF public compatible avec llama.cpp et son modèle de conversation. Le catalogue propose Franz pour le tri local (moteur ONNX) et des modèles GGUF pour le dialogue. Au-delà de 500 Mo, autoriser explicitement le gros fichier. Le moteur GGUF embarqué accepte un fichier de moins de 2 Gio. Le téléchargement est conservé dans le profil WebView2 du poste. La sélection permet de revenir au modèle intégré. Les poids et le moteur embarqués sont préparés à partir de versions épinglées avec vérification SHA-256.

Le **Mode économe pour le scan** est activé par défaut dans **Options → IA locale**. Il traite un seul mail à la fois avec des pauses. Décoché, le scan peut évaluer deux mails en parallèle avec un GGUF ou jusqu’à quatre avec Franz, selon le nombre de processeurs logiques disponibles. Le réglage est conservé sur le PC et prend effet au prochain lot en cours de scan. Le panneau peut être fermé pendant le traitement.

### Alertes et dialogue

Sous la boîte de réception, déplie **Alertes IA** puis ouvre l’assistant. Le scan couvre le dernier mois calendaire glissant dans tous les dossiers. Il démarre à la première ouverture pour la période et le modèle, et peut être relancé ou suspendu. Le client lit les objets et des extraits de texte sans marquer les messages comme lus. Le panneau affiche la recherche, la progression, les évaluations du modèle, les règles, les résultats en mémoire et les exclusions. Le scan utilise la liste de chaque dossier et indique les dossiers refusés en cas de résultat partiel. Les résultats sont triés par niveau (Haut, Moyen, Bas) puis par date, avec pagination au-delà de 100 messages. Les décisions manuelles restent prioritaires lors d’un changement de modèle.

Les choix **Traité**, **Ignorer ce mail**, **Ignorer cet expéditeur** et les consignes « Ignorer le sujet : … » ou « Suivre le sujet : … » sont conservés dans le profil local par serveur et compte. Le dialogue utilise jusqu’à quatre suggestions actives pour répondre à une question. Les douze derniers échanges restent accessibles après redémarrage. « Supprimer la demande » efface la question et sa réponse du dialogue local. Les consignes mémorisées peuvent être retirées dans « Décisions mémorisées ».

## Compilation

La compilation nécessite le SDK .NET 10, Python 3 et un accès à NuGet, npm et Hugging Face lors de la première préparation.

```powershell
python AI/prepare.py
dotnet publish CarbonioDesktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:EnableCompressionInSingleFile=true
```

L’exécutable inclut le runtime .NET. Installe le [runtime Microsoft Edge WebView2](https://developer.microsoft.com/fr-fr/microsoft-edge/webview2/) sur le poste au besoin.

La lecture des QR codes utilise ZXing.Net et ses liaisons Windows, distribués sous licence Apache 2.0. Voir `ZXing-LICENSE.txt`.
