using System.Collections.Generic;

namespace Sors.Apskaita5.Import.Mapping
{
    /// <summary>
    /// Chooses the VAT declaration schema for a line. A line can only name a schema by its
    /// external code, and Apskaita5 books the first schema in its list with that external code,
    /// so every candidate is judged by the schema the host will actually book.
    /// </summary>
    internal sealed class VatSchemaResolver
    {
        private readonly ImportLookups _lookups;
        private readonly ImportOptions _options;

        public VatSchemaResolver(ImportLookups lookups, ImportOptions options)
        {
            _lookups = lookups;
            _options = options;
        }

        /// <summary>
        /// The external code to put on the line ("" lets the host use the service's own schema
        /// or no schema). Returns null and sets <paramref name="error"/> when nothing fits.
        /// </summary>
        public string? Resolve(string vatClass, ServiceRecord? service, double vatRate, out string? error)
        {
            error = null;
            InvoiceDirection direction = _options.Direction;

            if (!Text.IsBlank(vatClass))
            {
                string? code = ResolveTaxCode(vatClass.Trim(), vatRate, out error);
                if (code != null) return code;
                if (service != null && service.Schema(direction) != null)
                {
                    error = null;
                    return string.Empty;
                }
                if (_options.AllowNullVatSchema)
                {
                    error = null;
                    return string.Empty;
                }
                return null;
            }

            // Without a vatclass the host books a service line with the service's own schema
            // object when the external code is empty, so no lookup ambiguity applies.
            if (service != null && service.Schema(direction) != null) return string.Empty;

            VatSchemaRecord? fallback = _options.DefaultVatSchema;
            if (fallback == null || (fallback.Id == 0 && Text.IsBlank(fallback.ExternalCode)))
            {
                if (_options.AllowNullVatSchema) return string.Empty;
                error = Messages.SchemaDefaultMissing;
                return null;
            }
            if (Text.IsBlank(fallback.ExternalCode))
            {
                if (_options.AllowNullVatSchema) return string.Empty;
                error = Messages.F(Messages.SchemaDefaultNoExternalCode, fallback.Name);
                return null;
            }
            VatSchemaRecord? booked = _lookups.HostSchemaForExternalCode(fallback.ExternalCode) ?? fallback;
            if (booked != fallback && booked.Id != fallback.Id && !booked.Fits(direction))
            {
                if (_options.AllowNullVatSchema) return string.Empty;
                error = Messages.F(Messages.SchemaDefaultHostPicksOther, fallback.Name, fallback.ExternalCode.Trim(),
                    booked.Name, Messages.ForTradedType(booked.TradedType));
                return null;
            }
            return fallback.ExternalCode.Trim();
        }

        private string? ResolveTaxCode(string taxCode, double vatRate, out string? error)
        {
            error = null;
            InvoiceDirection direction = _options.Direction;

            var candidates = new List<VatSchemaRecord>();
            foreach (var schema in _lookups.VatSchemas)
            {
                if (!Text.IsBlank(schema.ExternalCode) && Text.EqualsIgnoreCase(schema.TaxCode, taxCode))
                    candidates.Add(schema);
            }
            // Databases set up before Apskaita5 had a tax code field carry the i.SAF code
            // in the external code instead.
            if (candidates.Count == 0)
            {
                foreach (var schema in _lookups.VatSchemas)
                {
                    if (Text.EqualsIgnoreCase(schema.ExternalCode, taxCode)) candidates.Add(schema);
                }
            }

            VatSchemaRecord? best = null;
            VatSchemaRecord? blockedBy = null;
            VatSchemaRecord? blockedCandidate = null;
            int bestScore = int.MinValue;
            foreach (var candidate in candidates)
            {
                if (!candidate.Fits(direction)) continue;
                VatSchemaRecord booked = _lookups.HostSchemaForExternalCode(candidate.ExternalCode) ?? candidate;
                if (!booked.Fits(direction))
                {
                    if (blockedBy == null)
                    {
                        blockedBy = booked;
                        blockedCandidate = candidate;
                    }
                    continue;
                }
                int score = Score(booked, direction, vatRate) * 2 + (booked == candidate ? 1 : 0);
                if (score > bestScore)
                {
                    best = booked;
                    bestScore = score;
                }
            }

            if (best != null) return best.ExternalCode.Trim();

            if (blockedBy != null && blockedCandidate != null)
                error = Messages.F(Messages.SchemaHostPicksOther, blockedCandidate.Name, taxCode,
                    blockedCandidate.ExternalCode.Trim(), blockedBy.Name, Messages.ForTradedType(blockedBy.TradedType));
            else
                error = Messages.F(Messages.SchemaNotFound, taxCode, Messages.ForDirection(direction));
            return null;
        }

        private static int Score(VatSchemaRecord schema, InvoiceDirection direction, double vatRate)
        {
            int score = 0;
            if (!schema.IsObsolete) score += 8;
            if (schema.TradedType != SchemaTradedType.All && schema.Fits(direction)) score += 4;
            if (schema.VatRate == vatRate) score += 2;
            if (!schema.VatIsVirtual) score += 1;
            return score;
        }
    }
}
