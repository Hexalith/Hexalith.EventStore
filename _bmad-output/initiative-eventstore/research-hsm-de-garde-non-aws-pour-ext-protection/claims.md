---
topic: HSM de garde non-AWS pour EXT-PROTECTION-1
type: technical
decision: Choisir le premier candidat à tester, sans achat ni qualification
preset: quick
created: 2026-12-08T16:56
---

- (decision) Confirmation utilisateur du maintien de Scaleway et OpenBao et de l’évaluation d’un HSM de garde distinct non-AWS. Recherche ciblée directe, documentation publique et preuve de mécanisme locale, sans provisioning, contact ni achat.
- (source) Documentation officielle Securosys, Thales, Fortanix et IBM, consultée le 2026-12-08. Digest interop-and-restoration-r1.md.
- (event) SoftHSM 2.6.1, compilation C17 avec -Wall -Wextra -Werror, quatre étapes réussies. Le premier lancement a été bloqué par le chemin d’installation du module, corrigé en passant --module dans l’espace temporaire.
- (claim) ref=[1] status=unverified class=compatibility pub=2026-12 — Primus documente AES wrap/unwrap matériel et les attributs de confiance. Combinaison exacte non testée sur matériel.
- (claim) ref=[2] status=unverified class=compatibility pub=2026-12 — Extraction désactivée peut préserver le wrapping symétrique sans clair selon la configuration et les attributs. Preuve fournisseur seule.
- (claim) ref=[3] status=unverified class=operations pub=2026-12 — Une clé invalidée est récupérable. Confirmer configuration effective sur la partition d’essai.
- (claim) ref=[4] status=unverified class=operations pub=2026-10 — Le service managé couvre les copies de maintenance USB. L’existence d’une exception pour la partition dédiée reste inconnue.
- (claim) ref=[5] status=unverified class=operations pub=2026-12 — Luna Cloud documente des snapshots de clés, distinct du modèle appliance Network.
- (claim) ref=[6] status=unverified class=compatibility pub=2026-12 — Luna Network documente des politiques d’export et de clonage. Le scénario de migration exact reste à tester.
- (claim) ref=[7] status=unverified class=operations pub=2026-12 — Le stockage externe SKS dépend du SMK et des règles de clonage.
- (claim) ref=[8] status=unverified class=compatibility pub=2026-08 — Fortanix documente unwrap en objet et wrap ciblé. Pas de preuve de la frontière physique ou de l’impossibilité de réimport.
- (claim) ref=[9] status=unverified class=operations pub=2026-12 — Fortanix Key Undo peut rendre une destruction réversible.
- (claim) ref=[10] status=unverified class=availability pub=2026-03 — IBM annonce la fin de création d’instances HPCS. Pas de commande ni de souscription tentée.
- (claim) ref=[11] status=verified class=mechanism pub=2026-12 — Exécution indépendante et reproductible du scénario synthétique local, uniquement SoftHSM.
- (event) Contrôle des 11 références et relecture structure/prose terminés. Candidat recommandé pour essai matériel uniquement. Plan Source inchangé, 41 cas, Live non exécuté.
