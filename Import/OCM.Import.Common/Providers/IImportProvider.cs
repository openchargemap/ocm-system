using OCM.API.Common.Model;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OCM.Import.Providers
{
    public interface IImportProvider
    {
        string GetProviderName();
        int GetProviderID();

        List<ChargePoint> Process(CoreReferenceData coreRefData);

        Task<bool> LoadInputFromURL(string url);
    }

    public interface IImportProviderWithInit : IImportProvider
    {
        void InitImportProvider();
    }

    /// <summary>
    /// A provider whose source names operators as free text, so some may not map to an OCM operator.
    /// Those locations still import, without an operator (or with a default one), and are reported.
    /// </summary>
    public interface IImportProviderWithUnmappedOperators : IImportProvider
    {
        /// <summary>
        /// Source operator names with no OCM operator mapping found by the last call to Process, and how many
        /// locations each one has.
        /// </summary>
        Dictionary<string, int> GetPostProcessingUnmappedOperators();
    }
}
