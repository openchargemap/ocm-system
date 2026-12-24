using OCM.API.Common.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OCM.Import.Providers.India
{
    /// <summary>
    /// Maps the charger/connector labels used in Indian public charging data (BEE, state nodal agencies) to OCM
    /// connection types.
    ///
    /// Indian standards involved:
    ///  - Bharat AC-001: 3 x 3.3kW single phase outlets using IEC 60309 industrial (blue, 2P+E) sockets.
    ///  - Bharat DC-001: 10-15kW DC using the GB/T 20234.3 DC connector.
    ///  - IS 17017-2-6 / 2-7 ("LEV AC" / "LEV DC", sometimes "Type 6" / "Type 7"): light EV connectors for
    ///    two- and three-wheelers. OCM may have no matching connection type; then the connection is Unknown and
    ///    the source label is kept in the connection comments.
    /// Connection types that are not in <see cref="StandardConnectionTypes"/> are looked up by title, so no
    /// unverified ID is hard-coded.
    /// </summary>
    public class IndiaConnectionTypes
    {
        public class Mapping
        {
            public int ConnectionTypeID { get; set; }
            public StandardCurrentTypes CurrentType { get; set; }
            public bool IsLightEV { get; set; }
        }

        private readonly int _iec60309Id;
        private readonly int _levAcId;
        private readonly int _levDcId;

        public IndiaConnectionTypes(CoreReferenceData coreRefData)
        {
            var types = coreRefData?.ConnectionTypes ?? new List<ConnectionType>();

            _iec60309Id = FindByTitle(types, "Blue Commando", "IEC 60309");
            _levAcId = FindByTitle(types, "IS 17017-2-6", "LEV AC", "Type 6");
            _levDcId = FindByTitle(types, "IS 17017-2-7", "LEV DC", "Type 7");
        }

        private static int FindByTitle(List<ConnectionType> types, params string[] titleFragments)
        {
            foreach (var fragment in titleFragments)
            {
                var match = types.FirstOrDefault(t => t.Title != null && t.Title.Contains(fragment, StringComparison.OrdinalIgnoreCase));
                if (match != null) return match.ID;
            }
            return (int)StandardConnectionTypes.Unknown;
        }

        public bool IsLightEV(int? connectionTypeId)
        {
            return connectionTypeId.HasValue
                && connectionTypeId != (int)StandardConnectionTypes.Unknown
                && (connectionTypeId == _levAcId || connectionTypeId == _levDcId);
        }

        public Mapping Map(string label)
        {
            var l = (label ?? "").ToLowerInvariant().Replace("–", "-").Replace("_", " ");
            var compact = l.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "");

            Mapping M(int id, StandardCurrentTypes current, bool lev = false) => new Mapping { ConnectionTypeID = id, CurrentType = current, IsLightEV = lev };

            // light EV connectors first: their labels also contain "ac"/"dc"
            if (l.Contains("lev") || compact.Contains("1701726") || compact.Contains("1701727") || compact.Contains("type6") || compact.Contains("type7"))
            {
                var isDc = l.Contains("dc") || compact.Contains("1701727") || compact.Contains("type7");
                return isDc
                    ? M(_levDcId, StandardCurrentTypes.DC, lev: true)
                    : M(_levAcId, StandardCurrentTypes.SinglePhaseAC, lev: true);
            }

            if (compact.Contains("ccs") || compact.Contains("combo"))
                return M((int)StandardConnectionTypes.CCSComboType2, StandardCurrentTypes.DC);

            if (compact.Contains("chademo"))
                return M((int)StandardConnectionTypes.CHAdeMO, StandardCurrentTypes.DC);

            if (compact.Contains("bharatdc") || compact.Contains("dc001") || compact.Contains("gbt"))
                return M((int)StandardConnectionTypes.GB_T_DC, StandardCurrentTypes.DC);

            if (compact.Contains("bharatac") || compact.Contains("ac001") || compact.Contains("iec60309") || compact.Contains("commando"))
                return M(_iec60309Id, StandardCurrentTypes.SinglePhaseAC);

            // "Type-II AC", "Type 2", "Type2" (check before Type 1, "typeii" contains "typei")
            if (compact.Contains("typeii") || compact.Contains("type2") || compact.Contains("mennekes"))
                return M((int)StandardConnectionTypes.MennekesType2, StandardCurrentTypes.SinglePhaseAC);

            if (compact.Contains("typei") || compact.Contains("type1") || compact.Contains("j1772"))
                return M((int)StandardConnectionTypes.J1772, StandardCurrentTypes.SinglePhaseAC);

            if (compact.Contains("tesla"))
                return M((int)StandardConnectionTypes.TeslaSupercharger, StandardCurrentTypes.DC);

            var current = l.Contains("dc") ? StandardCurrentTypes.DC : StandardCurrentTypes.SinglePhaseAC;
            return M((int)StandardConnectionTypes.Unknown, current);
        }
    }
}
