/*
    Copyright 2026 Alastair Lundy

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.
 */

using System.IO.Abstractions;
using DiffToJsonLib.Reasoning;
using Microsoft.Extensions.DependencyInjection;

namespace DiffToJsonLib;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the capability cache and reasoning effort matrix as singletons.
        /// Requires <see cref="IFileSystem"/> and uses <see cref="IFetcher"/> and
        /// <see cref="TimeProvider"/> if registered.
        /// </summary>
        public IServiceCollection AddDiffToJson()
        {
            services.AddSingleton<CapabilityCache>(sp =>
                new CapabilityCache(
                    sp.GetRequiredService<IFileSystem>(),
                    fetcher: sp.GetService<IFetcher>(),
                    timeProvider: sp.GetService<TimeProvider>()));
            services.AddSingleton<IReasoningEffortMatrix>(sp =>
                new ModelsDevReasoningEffortMatrix(sp.GetRequiredService<CapabilityCache>()));
            return services;
        }
    }
}
