using System;
using System.Collections.Generic;

namespace Sors.Apskaita5.Import.Mapping
{
    /// <summary>
    /// Chooses the VAT declaration schema for a line. A line can only name a schema by its
    /// external code, and Apskaita5 books the first schema in its list with that external code,
    /// so only a schema that is the first with its external code can be used.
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
                bool ambiguous;
                string? code = ResolveTaxCode(vatClass.Trim(), service, vatRate, out error, out ambiguous);
                if (code != null) return code;
                if (_options.AllowNullVatSchema || (!ambiguous && ServiceSchemaServes(service, vatClass.Trim())))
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
            if (booked.Id != fallback.Id)
            {
                if (_options.AllowNullVatSchema) return string.Empty;
                error = Messages.F(Messages.SchemaDefaultHostPicksOther, fallback.Name, fallback.ExternalCode.Trim(),
                    booked.Name, Messages.ForTradedType(booked.TradedType));
                return null;
            }
            return fallback.ExternalCode.Trim();
        }

        /// <summary>An empty external code makes the host book the service's schema, wrong for a line with another tax code.</summary>
        private bool ServiceSchemaServes(ServiceRecord? service, string taxCode)
        {
            VatSchemaRecord? schema = service == null ? null : service.Schema(_options.Direction);
            return schema != null && (Text.IsBlank(schema.TaxCode) || Text.EqualsIgnoreCase(schema.TaxCode, taxCode));
        }

        private string? ResolveTaxCode(string taxCode, ServiceRecord? service, double vatRate, out string? error, out bool ambiguous)
        {
            error = null;
            ambiguous = false;
            InvoiceDirection direction = _options.Direction;

            var candidates = new List<VatSchemaRecord>();
            foreach (var schema in _lookups.VatSchemas)
            {
                if (schema.Fits(direction) && Text.EqualsIgnoreCase(schema.TaxCode, taxCode)) candidates.Add(schema);
            }
            // Databases set up before Apskaita5 had a tax code field carry the i.SAF code
            // in the external code instead.
            if (candidates.Count == 0)
            {
                foreach (var schema in _lookups.VatSchemas)
                {
                    if (schema.Fits(direction) && Text.IsBlank(schema.TaxCode) && Text.EqualsIgnoreCase(schema.ExternalCode, taxCode))
                        candidates.Add(schema);
                }
            }

            if (candidates.Count == 0)
            {
                error = Messages.F(Messages.SchemaNotFound, taxCode, Messages.ForDirection(direction));
                return null;
            }

            candidates = Narrow(candidates, schema => !schema.IsObsolete);
            candidates = Narrow(candidates, schema => schema.VatRate == vatRate);
            // Apskaita5's own schema list has several schemas per tax code and direction (a sale and
            // a debit note are both PVM1), so the schema the user set up for the service or chose
            // in the dialog decides between them.
            VatSchemaRecord? chosen = Find(service == null ? null : service.Schema(direction), candidates)
                ?? Find(_options.DefaultVatSchema, candidates);
            if (chosen == null)
            {
                candidates = Narrow(candidates, schema => !Text.IsBlank(schema.ExternalCode));
                candidates = Narrow(candidates, schema => schema.TradedType != SchemaTradedType.All);
                candidates = Narrow(candidates, schema => !schema.VatIsVirtual);
                if (candidates.Count > 1)
                {
                    var names = new List<string>();
                    foreach (var candidate in candidates) names.Add("„" + candidate.Name + "“");
                    error = Messages.F(Messages.SchemaAmbiguous, taxCode, Messages.ForDirection(direction), Text.Join(", ", names));
                    ambiguous = true;
                    return null;
                }
                chosen = candidates[0];
            }
            if (Text.IsBlank(chosen.ExternalCode))
            {
                error = Messages.F(Messages.SchemaNoExternalCode, chosen.Name, taxCode);
                return null;
            }
            if (!HostBooks(chosen))
            {
                VatSchemaRecord booked = _lookups.HostSchemaForExternalCode(chosen.ExternalCode)!;
                error = Messages.F(Messages.SchemaHostPicksOther, chosen.Name, taxCode,
                    chosen.ExternalCode.Trim(), booked.Name, Messages.ForTradedType(booked.TradedType));
                return null;
            }
            return chosen.ExternalCode.Trim();
        }

        /// <summary>The schemas the condition holds for, or all of them if it holds for none.</summary>
        private static List<VatSchemaRecord> Narrow(List<VatSchemaRecord> schemas, Predicate<VatSchemaRecord> condition)
        {
            List<VatSchemaRecord> matching = schemas.FindAll(condition);
            return matching.Count > 0 ? matching : schemas;
        }

        private static VatSchemaRecord? Find(VatSchemaRecord? schema, List<VatSchemaRecord> candidates)
        {
            if (schema == null) return null;
            foreach (var candidate in candidates)
            {
                if (candidate.Id == schema.Id) return candidate;
            }
            return null;
        }

        private bool HostBooks(VatSchemaRecord schema)
        {
            VatSchemaRecord? booked = _lookups.HostSchemaForExternalCode(schema.ExternalCode);
            return booked == null || booked.Id == schema.Id;
        }
    }
}
