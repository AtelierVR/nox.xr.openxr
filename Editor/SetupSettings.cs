using System.Linq;
using Nox.CCK.Mods.Cores;
using Nox.CCK.Mods.Initializers;
using Nox.CCK.Utils;
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace Nox.XR.OpenXR.Editor {
	/// <summary>
	/// Réglages OpenXR appliqués à l'ouverture de l'éditeur.
	///
	/// <para>
	/// Les réglages communs (démarrage automatique, liste des loaders selon l'OS) sont gérés par
	/// <c>XRSettingsSetup</c> de nox.xr : ici il ne reste que le spécifique OpenXR.
	/// </para>
	/// </summary>
	public class SetupSettings : IEditorModInitializer {
		/// <summary>Groupe de build visé (l'éditeur joue en Standalone sous Windows).</summary>
		private const BuildTargetGroup Group = BuildTargetGroup.Standalone;

		/// <summary>
		/// Groupes de features à activer (<i>Project Settings &gt; XR Plug-in Management &gt; OpenXR &gt;
		/// Feature Groups</i>). On les cible par leur id pour ne pas dépendre de l'assembly qui les
		/// déclare : leurs listes <c>Required</c>/<c>Default</c> sont appliquées par
		/// <see cref="OpenXRFeatureSetManager.SetFeaturesFromEnabledFeatureSets"/>.
		/// </summary>
		private static readonly string[] FeatureSetIds = {
			// VIVE XR Support (com.htc.upm.vive.openxr) : regroupe les features HTC/VIVE.
			"com.htc.vive.openxr.featureset.vivexr"
		};

		/// <summary>
		/// Features à activer en plus du groupe, car elles n'y sont pas déclarées. Elles sont
		/// activées <b>après</b> la synchronisation des groupes, qui sinon pourrait les désactiver.
		/// </summary>
		private static readonly string[] FeatureIds = {
			// HTC VIVE Tracker Profile (com.htc.upm.vive.openxr) : profil XR_HTCX_vive_tracker_interaction,
			// indispensable pour les Vive Trackers (rôles SteamVR) — absent du groupe VIVE.
			"com.massive.openxr.feature.input.htcvivetracker",
			// Le groupe ne déclare que le profil Focus 3 : Cosmos non plus n'y est pas.
			"vive.openxr.feature.cosmoscontroller"
		};

		public void OnInitializeEditor(IEditorModCoreAPI api)
			// Les groupes de features d'OpenXR ne sont initialisés qu'au premier tick de l'éditeur : on
			// diffère pour ne pas dépendre de l'ordre de chargement des initialiseurs.
			=> EditorApplication.delayCall += Apply;


		public void OnDisposeEditor() { }


		/// <summary>
		/// Active le groupe VIVE (et ses éventuelles features requises/par défaut) puis les features
		/// listées dans <see cref="FeatureIds"/>. Unity ne livre pas le profil des manettes HTC Vive
		/// Focus 3 : sans lui les manettes bougent (pose) mais aucun bouton/gâchette n'est lié.
		/// </summary>
		private static void Apply() {
			var changed = EnableFeatureSets();

			// La synchro des groupes est aussi ce qui persiste leur état (OpenXREditorSettings) :
			// on l'appelle dès qu'un groupe a changé, avant d'activer les features hors groupe.
			if (changed)
				SyncFeatureSets();

			changed |= EnableFeatures();
			if (!changed)
				return;

			var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(Group);
			if (settings)
				EditorUtility.SetDirty(settings);

			AssetDatabase.SaveAssets();
		}

		/// <summary>
		/// Applique l'état des groupes : c'est cet appel qui active leurs features requises/par défaut et
		/// qui persiste la sélection. Tant que l'éditeur n'a pas initialisé ses groupes, on réessaie aux
		/// ticks suivants (borné, pour ne pas boucler).
		/// </summary>
		private static void SyncFeatureSets(int attempt = 0) {
			try {
				OpenXRFeatureSetManager.SetFeaturesFromEnabledFeatureSets(Group);
			} catch (System.Exception e) {
				if (attempt >= 3) {
					Logger.LogError(new System.Exception("OpenXR feature sets could not be synced.", e), tag: nameof(SetupSettings));
					return;
				}

				EditorApplication.delayCall += () => SyncFeatureSets(attempt + 1);
			}
		}

		/// <summary>Active les groupes de <see cref="FeatureSetIds"/> pour <see cref="Group"/>.</summary>
		private static bool EnableFeatureSets() {
			var changed = false;

			foreach (var id in FeatureSetIds) {
				var set = GetFeatureSet(id);
				if (set == null || set.isEnabled)
					continue;

				set.isEnabled = true;
				changed = true;
			}

			return changed;
		}

		/// <summary>
		/// Active les features de <see cref="FeatureIds"/>. Le plugin vient peut-être d'être ajouté :
		/// l'asset de settings ne connaît alors pas encore les features, on le rafraîchit une fois.
		/// </summary>
		private static bool EnableFeatures() {
			var features = FeatureHelpers.GetFeatureWithIdForBuildTarget(Group, FeatureIds[0]) == null
				? RefreshAndGetFeatures()
				: GetFeatures();

			var changed = false;
			foreach (var feature in features) {
				if (feature == null || feature.enabled)
					continue;

				feature.enabled = true;
				EditorUtility.SetDirty(feature);
				changed = true;
			}

			return changed;
		}

		private static OpenXRFeature[] GetFeatures()
			=> FeatureIds
				.Select(id => FeatureHelpers.GetFeatureWithIdForBuildTarget(Group, id))
				.ToArray();

		private static OpenXRFeature[] RefreshAndGetFeatures() {
			FeatureHelpers.RefreshFeatures(Group);
			return GetFeatures();
		}

		/// <summary>Groupe de features inconnu de l'asset : on le rafraîchit une fois avant d'abandonner.</summary>
		private static OpenXRFeatureSetManager.FeatureSet GetFeatureSet(string id) {
			var set = OpenXRFeatureSetManager.GetFeatureSetWithId(Group, id);
			if (set != null)
				return set;

			FeatureHelpers.RefreshFeatures(Group);
			return OpenXRFeatureSetManager.GetFeatureSetWithId(Group, id);
		}
	}
}
