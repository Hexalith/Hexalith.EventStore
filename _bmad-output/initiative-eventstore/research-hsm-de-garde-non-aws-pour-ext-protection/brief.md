# Périmètre de l’évaluation

Choisir quel HSM non-AWS mérite le premier essai matériel d’EXT-PROTECTION-1. Scaleway reste l’hébergeur et OpenBao conserve les secrets et le HMAC opérationnels. Le HSM est un plan de garde distinct.

- Vérifier le réenveloppement vers une génération explicitement choisie, sans renvoyer de clé en clair au client.
- Distinguer une suppression visible par API d’une destruction qui survit aux restaurations, à la réplication et aux procédures de maintenance.
- Distinguer la récupération des survivants du rejet d’un écrivain ou d’une autorité restaurés à une révision périmée.

Approche ciblée, une passe documentaire et un essai local reproductible sur clés synthétiques. Aucun prix, achat, contact fournisseur ni déploiement n’est dans ce périmètre. Aucun changement de registre ou de date.
