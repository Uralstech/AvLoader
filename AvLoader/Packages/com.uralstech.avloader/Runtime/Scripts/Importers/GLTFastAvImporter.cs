// Copyright 2026 URAV ADVANCED LEARNING SYSTEMS PRIVATE LIMITED
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

#if GLTFAST_INSTALLED
using System;
using System.IO;
using System.Threading;
#if GLTFAST_7_OR_HIGHER_INSTALLED
using Unity.Cloud.Gltfast;
using Unity.Cloud.Gltfast.Loading;
using Unity.Cloud.Gltfast.Logging;
using Unity.Cloud.Gltfast.Materials;
#else
using GLTFast;
using GLTFast.Loading;
using GLTFast.Logging;
using GLTFast.Materials;
#endif
using UnityEngine;

#nullable enable
namespace Uralstech.AvLoader.Importers
{
    /// <summary>
    /// Imports glTF avatars using <a href="https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.15/manual/index.html">glTFast</a>.
    /// </summary>
    public class GLTFastAvImporter : IAvImporter
    {
        /// <summary>
        /// Optional factory for custom glTFast GameObjectInstantiators.
        /// </summary>
        public Func<GltfImport, GameObject, Awaitable<GameObjectInstantiator>>? InstantiatorFactory;

        /// <summary>Optional custom glTFast InstantiationSettings.</summary>
        public InstantiationSettings? InstantiationSettings;

        /// <summary>Optional custom glTFast ImportSettings.</summary>
        public ImportSettings? ImportSettings;

        /// <summary>Optional custom glTFast download provider.</summary>
        public IDownloadProvider? DownloadProvider;

#if GLTFAST_7_OR_HIGHER_INSTALLED
        /// <summary>Optional custom glTFast frame budget.</summary>
        public FrameBudget? FrameBudget;
#else
        /// <summary>Optional custom glTFast defer agent.</summary>
        public IDeferAgent? DeferAgent;
#endif

        /// <summary>Optional custom glTFast material generator.</summary>
        public IMaterialGenerator? MaterialGenerator;

        /// <summary>Optional custom glTFast logger.</summary>
        public ICodeLogger? Logger;

        /// <inheritdoc/>
        public bool SupportsFormat(AvModelFileExtension format) =>
            format is AvModelFileExtension.GLTF or AvModelFileExtension.GLB or AvModelFileExtension.GLTFAny;

        /// <inheritdoc/>
        public async Awaitable<LoadedAv?> ImportAvatarAsync(AvSourceData rawData, bool throwOnFail, CancellationToken token = default)
        {
#if GLTFAST_7_OR_HIGHER_INSTALLED
            FrameBudget? deferAgent = FrameBudget;
#if UNITY_EDITOR
            if (!UnityEditor.EditorApplication.isPlaying && deferAgent == null)
                deferAgent = Unity.Cloud.Gltfast.FrameBudget.Unlimited;
#endif
#else
            IDeferAgent? deferAgent = DeferAgent;
#if UNITY_EDITOR
            if (!UnityEditor.EditorApplication.isPlaying && deferAgent == null)
                deferAgent = new UninterruptedDeferAgent();
#endif
#endif

            GltfImport import = new(DownloadProvider, deferAgent, MaterialGenerator, Logger);
            Uri? modelUri = !string.IsNullOrEmpty(rawData.ModelPath) ? new Uri(rawData.ModelPath) : null;

#if GLTFAST_7_OR_HIGHER_INSTALLED
            bool success = await import.LoadAsync(rawData.Model, modelUri, ImportSettings, token);
#else
            bool success = await import.Load(rawData.Model, modelUri, ImportSettings, token);
#endif
            if (!success)
            {
                import.Dispose();
                if (throwOnFail) throw new InvalidDataException("Could not import glTF avatar.");
                
                Debug.LogWarning($"{nameof(GLTFastAvImporter)}: Could not import glTF avatar.");
                return null;
            }

            GameObject gameObject = new(rawData.Metadata.Id);
            gameObject.SetActive(false);

            if (await GetGameObjectInstantiatorAndDisposeOnFail(import, gameObject, throwOnFail) is not GameObjectInstantiator instantiator)
                return null;

#if GLTFAST_7_OR_HIGHER_INSTALLED
            success = await import.InstantiateMainSceneAsync(instantiator, token) != null;
#else
            success = await import.InstantiateMainSceneAsync(instantiator, token);
#endif
            if (success)
                return new LoadedGLTFastAv(
                    gameObject, import, rawData.Metadata,
                    rawData.FullRender, rawData.BustRender,
                    typeof(GLTFastAvImporter)
                );
            
            import.Dispose();
            UnityEngine.Object.Destroy(gameObject);

            if (throwOnFail) throw new InvalidDataException("Could not import glTF main scene.");
            Debug.LogWarning($"{nameof(GLTFastAvImporter)}: Could not import glTF main scene.");
            return null;
        }

        private async Awaitable<GameObjectInstantiator?> GetGameObjectInstantiatorAndDisposeOnFail(GltfImport import, GameObject gameObject, bool throwOnFail)
        {
            if (InstantiatorFactory is null)
                return new GameObjectInstantiator(import, gameObject.transform, Logger, InstantiationSettings);
            
            try
            {
                return await InstantiatorFactory(import, gameObject);
            }
            catch (Exception ex)
            {
                import.Dispose();
                UnityEngine.Object.Destroy(gameObject);

                if (throwOnFail) throw new AggregateException("Could not create instantiator due to exception from user code.", ex);
                Debug.LogWarning($"{nameof(GLTFastAvImporter)}: Could not create instantiator due to exception from user code:\n{ex}");
                return null;
            }
        }
    }
}
#endif
