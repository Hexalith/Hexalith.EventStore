---
title: 'Évaluation technique du HSM de garde non-AWS pour EXT-PROTECTION-1'
type: technical
topic: 'HSM de garde non-AWS'
decision: 'Choisir le premier candidat à tester, sans achat ni qualification'
source: 'Documentation publique et essai local synthétique'
status: complete
preset: quick
validation: normal
created: '2026-12-08'
updated: '2026-12-08'
verified_claims: 1
unverified_claims: 10
---

# HSM de garde non-AWS pour EXT-PROTECTION-1

**Recommandation. Évaluer d’abord une partition dédiée Securosys Primus sous contrôle du dépositaire.** Le fournisseur documente le mécanisme PKCS#11 et des politiques qui distinguent l’enveloppement symétrique de l’extraction en clair. Il documente aussi des chemins capables de conserver ou de restaurer les clés. Il faut donc éprouver une configuration exacte avant toute décision d’achat. Scaleway reste l’hébergeur et OpenBao conserve les secrets et le HMAC. [1] [2] [3] [4]

Cette note ne recommande ni achat ni déploiement. La Phase 0 reste bloquée et `TargetIntegrationDate` reste à `TBD`.

## Ce que l’essai SoftHSM a démontré

Le programme a utilisé SoftHSM 2.6.1 et deux générations de clés dans le même jeton logiciel. Il a réenveloppé la clé survivante vers la génération explicitement choisie en ne manipulant que des poignées et des enveloppes chiffrées. La lecture de la valeur des clés a été refusée. Une nouvelle session a constaté l’absence de l’ancienne génération et l’identité de la clé survivante a été vérifiée par CMAC. [11]

L’essai de restauration montre la limite de ce résultat. Une ancienne copie du jeton logiciel a rendu la clé cible utilisable, même après sa destruction dans le jeton actif. L’absence de la clé dans l’inventaire courant ne démontre ni l’effacement des copies ni la non-réapparition. L’essai SoftHSM ne valide ni le comportement d’un HSM physique, ni la migration entre partitions, ni la restauration prévue en Phase 0. [11]

## Candidats

| Candidat | Ce qui motive l’évaluation | Condition ou motif d’écartement |
| --- | --- | --- |
| **Securosys Primus dédié** | Enveloppement AES matériel, désenveloppement en objet et attributs de confiance documentés. Les règles d’export permettent d’envisager l’enveloppement symétrique des survivants avec une clé d’enveloppement non extractible, sans autoriser l’extraction en clair. [1] [2] | Éprouver le client et le firmware exacts sur une partition indépendante. Faire constater la disparition de l’ancienne génération sur toutes les copies, sans réactivation, sauvegarde réimportable ou dépendance à une procédure de maintenance non inventoriée. Ne pas assimiler une invalidation à une destruction. [3] [4] |
| **Thales Luna Network HSM 7** | Solution de repli sur appliance dédiée. Les politiques de partition permettent d’examiner séparément le clonage, l’export et le stockage externe SKS. [6] [7] | La voie entre générations reste à démontrer avec les politiques effectivement appliquées. Ne pas remplacer Luna Network HSM 7 par **Luna Cloud HSM**, dont les instantanés peuvent contenir les clés et permettent notamment de les récupérer après une suppression accidentelle. [5] |
| **Fortanix DSM dédié** | Voie exploratoire. Les API documentent le désenveloppement vers un objet DSM, puis l’enveloppement avec une autre clé. [8] | Les politiques d’annulation peuvent rendre la destruction réversible. L’absence de possibilité de réintroduction depuis les sauvegardes et la frontière physique n’ont pas été établies. [9] |
| **IBM Hyper Protect Crypto Services** | Exemple d’API de réenveloppement sans renvoi du clair. [10] | Écarté comme nouveau déploiement. IBM annonce l’arrêt de la création de nouvelles instances. [10] |

Les éléments fournisseurs sont des capacités ou risques documentés, pas des constats indépendants sur un matériel installé. Aucune offre n’est qualifiée. Les prix et la disponibilité d’un environnement d’essai n’ont pas été vérifiés.

## Demande d’évaluation prête à transmettre

1. **Configuration et accès.** Retourner la référence d’une partition Primus dédiée, le couple firmware/client PKCS#11, les rôles distincts d’opération et d’observation et les références d’accès. Aucun secret en clair dans le dossier. Décrire le modèle de panne couvert pour récupérer les survivants, y compris les répliques réellement nécessaires.
2. **Migration et restriction.** Sur des clés jetables, prouver le réenveloppement ciblé sans retour du clair, le refus de réenvelopper vers un destinataire non autorisé, la fermeture des objets temporaires après succès ou interruption et la conservation des données survivantes. Confirmer les attributs de confiance et d’export exacts. [1] [2]
3. **Coupure et restauration.** Inventorier les répliques, les copies de maintenance et les accès de restauration. Apporter une preuve vérifiable par un observateur indépendant que la génération cible a été détruite et ne peut être ni réactivée ni réintroduite. Une simple invalidation ne suffit pas. Restaurer un état antérieur pertinent avec un observateur indépendant et vérifier que les survivants restent récupérables tandis que les cibles restent illisibles. [3] [4]
## Preuves à conserver hors du domaine de restauration

Hors du domaine de restauration de l’application et du HSM, conserver le journal de transition, l’autorité de politique des copies et les résultats de destruction. P10 vérifie les copies désignées. P11 vérifie la non-réapparition après restauration. P41 vérifie qu’un écrivain et une autorité restaurés à un état périmé sont refusés sans effet. La récupération des survivants est une preuve distincte. [Plan gelé](../../../tools/ext-protection-1/plan.json)

**Critère de poursuite.** Accès à une partition d’évaluation et procédure de destruction vérifiable couvrant les copies du modèle de panne. Sans cela, ne pas adapter le produit à une simple suppression logique. Basculer sur Luna Network seulement si le dépositaire peut établir les mêmes garanties, y compris le trajet des survivants.

Aucun fournisseur n’a été contacté. Aucun matériel n’a été provisionné.

## Sources

| Réf. | Source | Publication ou mise à jour connue | Consultée | Confiance |
| --- | --- | --- | --- | --- |
| [1] | [Securosys, spécification PKCS#11](https://docs.securosys.com/pkcs/Concepts/specifications/) | Non datée | 2026-12-08 | Documentation fournisseur |
| [2] | [Securosys, politiques d’export](https://docs.securosys.com/primus-hsm/concepts_api/export/) | Non datée | 2026-12-08 | Documentation fournisseur |
| [3] | [Securosys, invalidation](https://docs.securosys.com/primus-hsm/Concepts/key_invalidation/) | Non datée | 2026-12-08 | Documentation fournisseur |
| [4] | [Securosys, sauvegardes CloudHSM](https://docs.securosys.com/cloudhsm/Architecture/backups/) | 2026-10-09 | 2026-12-08 | Documentation fournisseur |
| [5] | [Thales, snapshots Luna Cloud HSM](https://www.thalesdocs.com/dpod/services/luna_cloud_hsm/service/snapshots/index.html) | Non datée | 2026-12-08 | Documentation fournisseur |
| [6] | [Thales, politiques de partition Luna Network](https://thalesdocs.com/gphsm/luna/7/docs/network/Content/admin_partition/policies/partition_capabilities_and_policies.htm) | Non datée | 2026-12-08 | Documentation fournisseur |
| [7] | [Thales, architecture SKS](https://thalesdocs.com/gphsm/luna/7/docs/network/Content/Product_Overview/security.htm) | Non datée | 2026-12-08 | Documentation fournisseur |
| [8] | Fortanix, [désenveloppement](https://support.fortanix.com/apidocs/unwrap-a-security-object-with-another-security-object) et [enveloppement](https://support.fortanix.com/apidocs/wrap-a-security-object-with-another-security-object) | 2026-08 | 2026-12-08 | À confirmer sur la version réellement proposée |
| [9] | [Fortanix, fenêtre d’annulation de la destruction](https://support.fortanix.com/docs/fortanix-dsm-key-undo-policy) | Non datée pour la version lue | 2026-12-08 | Documentation fournisseur |
| [10] | [IBM, réenveloppement et fin du service HPCS](https://cloud.ibm.com/docs/hs-crypto?topic=hs-crypto-rewrap-keys) | Annonce de fin en 2026-03 | 2026-12-08 | Documentation fournisseur |
| [11] | [Journal SoftHSM](sandbox:/home/administrator/hexalith-protection-evidence/ext-protection-1/hsm-rewrap/pkcs11-epoch-probe.log) et [sonde C](sandbox:/home/administrator/hexalith-protection-evidence/ext-protection-1/hsm-rewrap/pkcs11_epoch_probe.c) | 2026-12-08 | 2026-12-08 | Exécuté localement, logiciel seulement |

**Fraîcheur.** Les capacités Fortanix datées d’août sont à revalider dès maintenant si ce candidat revient au premier plan. Pour les sources non datées, le calcul prend le mois de consultation comme point de départ. Revalider la compatibilité des deux premiers candidats avant le 1er janvier 2027, ou plus tôt dès que le firmware et le client proposés sont connus.
