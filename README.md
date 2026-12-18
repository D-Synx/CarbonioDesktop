# Carbonio Desktop — 0.7.8.6

[Français](#français) · [English](#english)

## Français

Carbonio Desktop est un client Windows pour Carbonio avec une aide locale à l’organisation. Les exemples ci-dessous sont **entièrement fictifs**.

### Télécharger la 0.7.8.6 pour Windows x64

- [CarbonioDesktop-0.7.8.6.exe](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.8.6/CarbonioDesktop-0.7.8.6.exe)
- [CarbonioDesktop-0.7.8.6.zip](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.8.6/CarbonioDesktop-0.7.8.6.zip)

La 0.7.8.6 corrige un blocage au démarrage qui pouvait laisser l’agenda vide et empêcher l’analyse des mails. Elle conserve les événements déjà chargés pendant une analyse partielle. Les deux téléchargements contiennent le même exécutable sans signature Authenticode.

[Notes de version](https://github.com/D-Synx/CarbonioDesktop/releases/tag/v0.7.8.6) · [Code source de la 0.7.8.6](https://github.com/D-Synx/CarbonioDesktop/tree/v0.7.8.6)

### Nouveautés de la 0.7.7.8

- **Documents et fichiers** — cartes avec miniatures pour les images compatibles et vignettes par type pour les autres formats.
- **Agenda, tâches et annuaire** — agenda agrandi dans sa vue dédiée, cartes de tâches avec priorité en couleur et présentation revue des contacts et listes de diffusion.
- **Assistant IA** — bouton discret avec une icône et regroupement des rappels en double.

### Fonctionnalités principales

- **Messagerie** — connexion par QR, profils protégés par Windows, dossiers repliables, filtres, colonnes ajustables et regroupement des conversations présentes sur la page courante. Les destinataires et certaines listes citées dans les réponses se déplient à la demande.
- **Rédaction** — mise en forme, signatures, réponses rapides et 160 modèles français consultables hors ligne, avec recherche et favoris. Le retour depuis un message modifié demande son enregistrement dans les brouillons Carbonio.
- **Assistant de rédaction** — Chocolatine 2 Q4_K_M se télécharge séparément dans les options, après choix de l’utilisateur. Le brouillon proposé doit être relu et inséré manuellement. Un contrôle signale certaines références alphanumériques omises, ainsi que certains champs à compléter.
- **Priorités et agenda** — analyse locale des mails, niveaux de priorité, choix des dossiers, suivi des décisions, vues agenda, tâches, visios et documents. Les événements détectés peuvent apparaître automatiquement dans l’agenda local et être retirés. Vérifiez les dates et propositions.
- **Rappels du jour** — panneau latéral facultatif, avance par défaut de 30 minutes ajustable globalement ou par rappel et notifications Windows facultatives pendant que l’application est ouverte. Les activités dont l’heure est passée ne sont plus proposées pour la journée.
- **Pièces jointes** — téléchargement des pièces détectées et aperçu des PDF et images compatibles. La recherche dans les documents et l’OCR nécessitent leur indexation.
- **Connexion et réseau** — journal DNS, TCP et HTTPS, choix entre proxy système et connexion directe, profils mémorisés et restauration des DNS IPv4 depuis l’écran de connexion.

### Captures de démonstration

Ces captures ont été produites avec des noms, adresses et contenus fictifs. L’agenda et les alertes affichés sont des exemples de présentation.

![Messagerie de démonstration](docs/images/messagerie.png)
![Assistant de priorisation](docs/images/alertes.png)
![Agenda de démonstration](docs/images/agenda.png)
![Rappels du jour](docs/images/rappels.png)
![Rédaction assistée](docs/images/redaction.png)

### Téléchargements archivés de la 0.7.7.8

Le correctif d’interface rend l’agenda mensuel plus compact, replie les actions des tâches, ajoute de la couleur à la rédaction et agrandit la fenêtre Alertes IA. [Code source du correctif](https://github.com/D-Synx/CarbonioDesktop/tree/60cd585feef0bc41ccb6a00c7e748d0fce807bd1)

- [Exécutable avec correctif](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.7.8/CarbonioDesktop-0.7.7.8-compact.exe)
- [Archive ZIP avec correctif](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.7.8/CarbonioDesktop-0.7.7.8-compact.zip)
- [Exécutable 0.7.7.8 d’origine](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.7.8/CarbonioDesktop-0.7.7.8.exe)
- [Archive ZIP 0.7.7.8 d’origine](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.7.8/CarbonioDesktop-0.7.7.8.zip)

### État et installation

La version 0.7.7.8 cible Windows x64, .NET 10 et WebView2. Les téléchargements Windows sont **non signés**. Retrouvez le code de cette version sur le [tag v0.7.7.8](https://github.com/D-Synx/CarbonioDesktop/tree/v0.7.7.8). Les notifications, les aperçus et les parcours complets avec un serveur Carbonio réel restent à confirmer sur Windows. Le modèle de rédaction représente environ 2,50 Go et son téléchargement est facultatif. Les recommandations de l’IA peuvent contenir des erreurs ou omettre des informations.

Les versions précédemment publiées sont disponibles dans [GitHub Releases](https://github.com/D-Synx/CarbonioDesktop/releases). Les instructions de compilation et le diagnostic réseau sont détaillés ci-dessous.

## English

Carbonio Desktop is a Windows client for Carbonio with local tools for organizing email. **All screenshots use fictional data.**

### Download 0.7.8.6 for Windows x64

- [CarbonioDesktop-0.7.8.6.exe](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.8.6/CarbonioDesktop-0.7.8.6.exe)
- [CarbonioDesktop-0.7.8.6.zip](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.8.6/CarbonioDesktop-0.7.8.6.zip)

Version 0.7.8.6 fixes a startup interruption that could leave the calendar empty and prevent mail scanning. It preserves existing calendar items during a partial scan. Both downloads contain the same executable, which has no Authenticode signature.

[Release notes](https://github.com/D-Synx/CarbonioDesktop/releases/tag/v0.7.8.6) · [0.7.8.6 source code](https://github.com/D-Synx/CarbonioDesktop/tree/v0.7.8.6)

### New in 0.7.7.8

- **Documents and files** — cards with thumbnails for supported images and file-type tiles for other formats.
- **Calendar, tasks and directory** — expanded calendar view, color-coded task priorities and redesigned contact and distribution list cards.
- **AI assistant** — icon-only button and duplicate daily reminders grouped together.

### Main features

- **Mail** — QR sign-in, Windows-protected profiles, collapsible folders, filters, resizable panes and conversation grouping within the currently loaded page. Recipient lists and some quoted recipient headers can be expanded when needed.
- **Compose** — formatting, signatures, quick replies and 160 offline French email templates with search and favorites. Returning from a modified composition saves it as a Carbonio draft.
- **Writing assistant** — Chocolatine 2 Q4_K_M is an optional separate download. Review and insert the generated draft yourself. Checks flag some missing alphanumeric references and unfilled placeholders.
- **Priorities and calendar** — local mail analysis, priority levels, folder selection, decision history, calendar, tasks, video meetings and documents. Detected events can be added automatically to the local calendar and removed. Review proposed dates and actions.
- **Today’s reminders** — optional right-hand panel, 30-minute default lead time adjustable globally or per reminder, and optional Windows notifications while the application is open. Timed activities already in the past are omitted.
- **Attachments** — download detected attachments and preview supported PDF and image files. Document text search and OCR require indexing.
- **Connection diagnostics** — DNS, TCP and HTTPS checks, system-proxy or direct connection, remembered profiles and IPv4 DNS restoration from the sign-in screen.

### Archived 0.7.7.8 downloads

The UI update makes month view more compact, collapses task actions, adds color to the composer and expands the AI Alerts window. [UI update source code](https://github.com/D-Synx/CarbonioDesktop/tree/60cd585feef0bc41ccb6a00c7e748d0fce807bd1)

- [Executable with UI update](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.7.8/CarbonioDesktop-0.7.7.8-compact.exe)
- [ZIP archive with UI update](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.7.8/CarbonioDesktop-0.7.7.8-compact.zip)
- [Original 0.7.7.8 executable](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.7.8/CarbonioDesktop-0.7.7.8.exe)
- [Original 0.7.7.8 ZIP archive](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.7.7.8/CarbonioDesktop-0.7.7.8.zip)

### Build and verification

Version 0.7.7.8 targets Windows x64, .NET 10 and WebView2. The Windows downloads are **unsigned**. The source for this release is available under the [v0.7.7.8 tag](https://github.com/D-Synx/CarbonioDesktop/tree/v0.7.7.8). Windows notifications, previews and complete workflows against a real Carbonio server still require Windows validation. The optional writing model is approximately 2.50 GB. AI suggestions can omit or misinterpret information.

To build, install the .NET 10 SDK and Python 3, then run `python AI/prepare.py` followed by the `dotnet publish` command in the **Compilation** section below. Previously published builds are available under [GitHub Releases](https://github.com/D-Synx/CarbonioDesktop/releases).

### Network diagnostics and IPv4 DNS restoration

Open **Journal et diagnostic** on the sign-in screen, enter the HTTPS server name and select **Analyser la connexion**. The report checks local DNS resolution, direct TCP connectivity and HTTPS using the selected connection mode. Compare the same checks on both computers, with and without WARP. Avoid sharing the journal if it contains information you do not wish to disclose.

To restore the IPv4 DNS configuration, expand **DNS IPv4 de la carte réseau**, choose the adapter that was changed and select **Restaurer les DNS précédents**. Windows requests administrator approval. The application restores its saved manual DNS addresses, or returns to automatic DHCP DNS if that was the saved state. Check the displayed addresses afterwards. This change affects the selected Windows adapter for all applications. The restoration workflow still needs validation on a Windows machine.

---

## Documentation détaillée en français


Carbonio Desktop est un client de messagerie Windows x64 qui se connecte à un compte Carbonio par QR code. Son assistant local aide à répondre à deux questions : **que dois-je traiter cette semaine, et quels rendez-vous arrivent ensuite ?**

## Archives des préversions Windows x64

- [Exécutable 0.6.0-preview.6](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.6.0-preview.6/CarbonioDesktop-0.6.0-preview.6.exe)
- [Même version au format ZIP](https://github.com/D-Synx/CarbonioDesktop/releases/download/v0.6.0-preview.6/CarbonioDesktop-0.6.0-preview.6.zip)

La preview.6 est distribuée sans signature Authenticode. SHA-256 de l’exécutable : `c2186860f06e70ba445c572b2af8096299275ec15664f8018d54142cb0b58271`. La [preview.3 signée](https://github.com/D-Synx/CarbonioDesktop/releases/tag/v0.6.0-preview.3) reste disponible.

## Rédaction locale dans la 0.7.0-preview.2

Dans **Paramètres → IA locale → Rédaction des mails**, cliquez sur **Télécharger Chocolatine 2**. Le modèle français Chocolatine‑2‑4B‑Instruct‑DPO‑v2.1, quantifié en i1‑Q4_K_M, occupe 2 497 280 832 octets. L’application télécharge le GGUF depuis Hugging Face à la demande et vérifie son SHA‑256 avant de l’activer. Le stockage se trouve dans `%LOCALAPPDATA%\CarbonioDesktop\Models`.

Dans un brouillon, ouvrez **Aide à la rédaction**, indiquez éventuellement une consigne puis choisissez **Proposer un texte**. Après téléchargement, le processeur du PC génère la proposition localement. Le premier chargement peut prendre du temps. Décochez **Utiliser Chocolatine pour la rédaction** pour revenir au fonctionnement précédent. Le réglage de priorité des mails reste indépendant.

## Diagnostiquer une connexion

Depuis l’écran du QR, ouvrez **Journal et diagnostic**, indiquez le nom HTTPS du serveur Carbonio et cliquez sur **Analyser la connexion**. Cet écran est aussi accessible après déconnexion. La sonde peut être lancée avant toute authentification.

| Étape du journal | Comment lire le résultat |
|---|---|
| DNS | Comparez les serveurs DNS des interfaces actives et les adresses obtenues pour le nom Carbonio. |
| TCP direct | Vérifie si le poste peut joindre directement le port du serveur. Un réseau imposant un proxy peut refuser cette sonde même si HTTPS via proxy fonctionne. |
| HTTPS et service mobile | Le client valide le certificat et interroge `/zx/auth/supported` en utilisant le chemin choisi. Une réponse du service permet ensuite de tester la clé QR. |

Pour comparer deux postes ou deux essais avec et sans WARP, gardez le même serveur et le même mode de proxy. Utilisez **Copier le journal** après chaque essai. Les clés, cookies et codes de validation sont exclus du journal. Les noms de serveurs et les adresses réseau y figurent.

### Tester Cloudflare et restaurer les DNS

1. Dans **Journal et diagnostic**, dépliez **DNS IPv4 de la carte réseau**. Choisissez la carte Wi-Fi ou Ethernet utilisée et relevez ses DNS actuels.
2. **Utiliser Cloudflare** propose de remplacer les DNS IPv4 de cette carte par `1.1.1.1` et `1.0.0.1`. Confirmez la carte, puis autorisez l’opération dans Windows. Le changement concerne les applications utilisant cette carte. Un serveur accessible par un nom interne peut dépendre des DNS de votre organisation.
3. Relancez **Analyser la connexion** et comparez les résultats avec le relevé initial.
4. Pour revenir en arrière, rouvrez la même rubrique depuis le même compte Windows, sélectionnez **la même carte** et cliquez sur **Restaurer les DNS précédents**. Confirmez l’autorisation administrateur. Le client réapplique la liste IPv4 sauvegardée ou le mode automatique DHCP selon la configuration initiale. Vérifiez le message du journal puis actualisez les cartes.

Cette préversion a été compilée pour Windows x64. L’application et la restauration des DNS sur une carte Windows réelle restent à valider.

## Navigation latérale

La barre à gauche des dossiers donne accès à Messagerie, Agenda, Contacts, Listes de diffusion, Chats, Fichiers, Tâches, Recherche et Paramètres. Le compteur de Messagerie indique les messages non lus. Le passage à l’agenda conserve le brouillon en cours. Les touches fléchées parcourent les rubriques.

Contacts recherche les adresses dans l’annuaire du serveur. Fichiers rassemble les pièces jointes et les liens indexés. Chats ouvre le module web Carbonio du serveur dans le navigateur.

## Premier scan avec l’IA

1. Connectez votre compte, puis ouvrez **Alertes IA** sous la boîte de réception. **Actualiser les priorités** lance le scan manuellement. Les compteurs indiquent combien de mails ont été évalués par le modèle, classés par règle, repris en mémoire ou écartés.
2. Consultez **Cette semaine**, puis les semaines suivantes. Un mail reçu le 2 décembre pour une visio le 17 apparaît dans la semaine du 14 décembre. Une fois la date passée, il sort des priorités. Un message sans échéance reste visible pendant sa semaine de réception.
3. Ouvrez **Agenda** depuis le bandeau pour afficher le mois, la semaine ou le jour. Les rendez-vous et visios datés détectés apparaissent automatiquement. Cliquez sur un événement pour modifier la date ou choisir **Retirer de l’agenda**. **Éléments retirés → Rétablir** permet de le récupérer.
4. Dans **Options → IA locale**, choisissez les dossiers à analyser. Le **mode économe**, actif par défaut, traite un mail à la fois. Vous pouvez aussi désactiver l’actualisation au démarrage.

Le scan relit un mois glissant dans les dossiers inclus. Il peut aussi faire remonter une échéance future trouvée dans un message plus ancien déjà en mémoire. Les réponses d’un même fil sont regroupées dans les priorités. Dans l’agenda, deux créneaux distincts du même fil peuvent apparaître séparément.

## Assistant d’organisation local

Ouvrir **Alertes IA** et scanner le dernier mois. Les événements et visios datés apparaissent dans **Agenda** dès leur détection. La fiche permet de les retirer et **Éléments retirés** de les rétablir. Les priorités regroupent les réponses par conversation. L’agenda distingue le type d’action et le créneau dans chaque fil. Pour les autres actions, vérifier le motif et la date dans **Propositions** avant de valider. Les dates relatives sont interprétées à partir du jour de réception. Une date manquante doit être précisée. La priorité choisie sur une fiche s’applique à toutes les actions du même mail. **Aujourd’hui** rassemble les éléments prévus ou reportés à ce jour. Déplier **À venir** pour voir les suivants. Un report change le jour de réapparition et conserve l’échéance. L’agenda est local, avec export iCalendar individuel.

Dans **Visios**, lire les détails pour récupérer les correspondants et les liens du message, puis saisir le compte-rendu. **Documents** permet d’indexer les mails du scan, puis d’extraire sur demande le contenu d’une pièce jointe. Les fichiers texte UTF-8 et Office Open XML sont lus localement. Les PDF (20 premières pages) et images utilisent l’OCR de Windows dans une langue installée. Limites de 12 Mio par pièce et 120 000 caractères conservés. Les liens sont inventoriés sans visiter leurs destinations.

**Recherche** réunit mails, actions, documents et comptes-rendus indexés. La recherche sémantique compare localement les vecteurs du début des contenus avec le modèle intégré et retient jusqu’à 20 correspondances. **Résumé IA** et **Proposer une réponse** utilisent le modèle de dialogue disponible. Relire le brouillon dans le rédacteur avant envoi. Le journal est propre au compte.

## Apparence de la messagerie régionale

Les six captures HTML pointent vers le shell 14.0.1 (révision `319170315ffad8e3f541f10bb20319085f5ce014`) et le module mails (révision `21dee67ff718b1a4c8eff80a1e4f3633d37da201`). Les feuilles liées `style.d2502157.css` et `54.css` ont été examinées séparément des styles du calendrier. Le premier fichier déclare Roboto. Les quatre graisses latines livrées correspondent octet pour octet aux fichiers WOFF2 servis par la Région. La licence accompagne les polices dans `Theme/Roboto-LICENSE.txt`.

La palette claire, ses états de survol, de focus et de sélection, ainsi que les couleurs d’avatars sont consignés dans `Theme/mail.css`. Le shell déclare Carbonio Design System 12.0.0. La configuration publique régionale consultée le 9 décembre 2026 désactive le mode sombre et indique les logos de l’instance. Le bandeau affiche le symbole Carbonio seul et la mention « UI Windows » suivie de la version de l’application.

Le bandeau gris mesure 3,75 rem, les en-têtes de dossier et de lecture 3 rem, les lignes de messages 4 rem et les avatars 2,625 rem. Le volet dossiers s’adapte à la largeur disponible. L’éditeur, les contrôles de session et la pagination sont propres au client Windows. La copie privée des pages ne fait pas partie des sources.

Références : [shell déployé](https://github.com/zextras/carbonio-shell-ui/tree/319170315ffad8e3f541f10bb20319085f5ce014), [module mails déployé](https://github.com/zextras/carbonio-mails-ui/tree/21dee67ff718b1a4c8eff80a1e4f3633d37da201), [bibliothèque de composants](https://www.npmjs.com/package/@zextras/carbonio-design-system/v/12.0.0).

## Ressources vérifiées dans la capture Save All Resources

La version 0.3.5 embarque les 28 fichiers Roboto WOFF2 de la capture. Les quatre graisses couvrent sept sous-ensembles de caractères. WebView2 choisit les fichiers par plage Unicode. La barre de rédaction utilise la feuille Oxide correspondant à TinyMCE 6.8.6 et les pictogrammes des quatre commandes disponibles.

La fenêtre adopte le favicon régional après association au serveur de la Région. Lorsqu’un message de cette instance référence le logo clair, `mail_logo24v3.jpg` ou `mail_trait24v3.png` dans le répertoire régional `/static/custom/`, le lecteur utilise les octets embarqués. L’auteur du message garde la maîtrise de sa signature. Le lecteur charge aussi les adresses exactes des images enregistrées dans les signatures du compte. Les autres images HTTPS distantes restent soumises au bouton de chargement.

## Utilisation

1. Lance `CarbonioDesktop-0.6.0-preview.6.exe` sur un poste Windows 11 x64 équipé du runtime Microsoft Edge WebView2.
2. Choisis **Connexion par QR**, colle le texte du QR ou sélectionne une image PNG, JPEG ou BMP. Vérifie le serveur et le compte affichés, puis confirme. Si le serveur l’exige, saisis aussi le code de validation en deux étapes.
3. Depuis la messagerie, ouvre tes dossiers et messages, recherche, rédige ou réponds. Tu peux aussi marquer un message comme lu ou non lu, le déplacer ou le mettre à la corbeille.

Sur le compte régional, **Boîte de réception** regroupe les messages directs de la réception et du dossier **Comments** situé à la racine ou directement dans la réception. Ses sous-dossiers restent accessibles sous **Boîte de réception**, avec leurs noms et leur hiérarchie. Cette présentation est locale au client Windows.

Le bouton **Filtres** dans le bandeau du dossier combine les critères Non lus, Marqués, Importants et Avec pièce jointe. Le tri par date, correspondant ou objet et les filtres portent sur tout le dossier. Les choix sont conservés par dossier pendant la session. En bas de la liste, la plage affichée accompagne les commandes Page précédente, Actualiser et Page suivante.

Fais glisser la séparation entre les dossiers et la liste des messages, ou celle entre la liste et la lecture. En rédaction, tu peux aussi ajuster la séparation entre les dossiers et l’éditeur. Les proportions sont mémorisées sur ce poste pour chaque vue. Un double-clic sur une séparation rétablit les largeurs par défaut de la vue. Au clavier, utilise Tab puis les flèches gauche et droite.

Windows chiffre les cookies et la clé mobile du QR avec DPAPI pour le compte Windows courant. Après expiration des cookies, le client utilise la clé mémorisée pour ouvrir une nouvelle session, au démarrage ou à la reprise d’activité. Carbonio peut demander son second facteur. Une panne réseau conserve la clé. Dans la preview.5, **Déconnexion** ferme la session locale et conserve les clés dans le coffre du compte Windows. Les profils sont présentés par compte, serveur et date. **Oublier cette clé** supprime le profil sélectionné. Une ancienne clé encore présente dans la session est reprise au démarrage. Une clé déjà effacée doit être réimportée.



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

### Dossiers et mini-guide

Dans **Options → IA locale → Choisir les dossiers analysés**, chaque compte retrouve sa propre arborescence. Un dossier peut hériter de son parent, utiliser le classement automatique, recevoir un niveau fixe (Haut, Moyen, Bas) ou être exclu. Une règle explicite du sous-dossier prend le dessus. Les anciens résultats sans dossier identifié sont masqués lorsqu’une règle est configurée, puis identifiés au prochain scan. Le **Mini-guide** explique les trois niveaux et le suivi d’une demande.

### Alertes et dialogue

Sous la boîte de réception, déplie **Alertes IA** puis ouvre l’assistant. Le scan couvre le dernier mois calendaire glissant dans tous les dossiers. Il démarre après connexion et chargement des dossiers si une actualisation est due et si l’option de démarrage est active, et peut être relancé ou suspendu. Le client lit les objets et des extraits de texte sans marquer les messages comme lus. Le panneau affiche la recherche, la progression, les évaluations du modèle, les règles, les résultats en mémoire et les exclusions. Le scan utilise la liste de chaque dossier et indique les dossiers refusés en cas de résultat partiel. Les résultats sont regroupés par semaine d’action puis par priorité (Haut, Moyen, Bas), avec pagination au-delà de 100 messages. Les décisions manuelles restent prioritaires lors d’un changement de modèle.

Les choix **Traité**, **Ignorer ce mail**, **Ignorer cet expéditeur** et les consignes « Ignorer le sujet : … » ou « Suivre le sujet : … » sont conservés dans le profil local par serveur et compte. Le dialogue utilise jusqu’à quatre suggestions actives pour répondre à une question. Les douze derniers échanges restent accessibles après redémarrage. « Supprimer la demande » efface la question et sa réponse du dialogue local. Les consignes mémorisées peuvent être retirées dans « Décisions mémorisées ».

## Compilation

La compilation nécessite le SDK .NET 10, Python 3 et un accès à NuGet, npm et Hugging Face lors de la première préparation.

```powershell
python AI/prepare.py
dotnet publish CarbonioDesktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:EnableCompressionInSingleFile=true
```

L’exécutable inclut le runtime .NET. Installe le [runtime Microsoft Edge WebView2](https://developer.microsoft.com/fr-fr/microsoft-edge/webview2/) sur le poste au besoin.

La lecture des QR codes utilise ZXing.Net et ses liaisons Windows, distribués sous licence Apache 2.0. Voir `ZXing-LICENSE.txt`.
