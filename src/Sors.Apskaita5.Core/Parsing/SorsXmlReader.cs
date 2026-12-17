// The element names and their meaning follow the ivesk.lt adapter that ships with Apskaita5
// (Documentation/InvoiceAdapter.cs, (c) Marius Dagys). This file is licensed under the
// Microsoft Public License (Ms-PL), see lib/apskaita5/LICENSE-Ms-PL.md.

using System;
using System.Globalization;
using System.IO;
using System.Xml;

namespace Sors.Apskaita5.Import.Parsing
{
    /// <summary>
    /// Reads a sors file (FORMAT.md version 1) or an older ivesk.lt file. Unknown elements and
    /// attributes are ignored, like the XmlSerializer the ivesk adapter used.
    /// </summary>
    internal static class SorsXmlReader
    {
        public const int SupportedMajorVersion = 1;

        public static RawFile Read(Stream stream)
        {
            var xml = new XmlDocument();
            xml.XmlResolver = null;
            try
            {
                using (XmlReader reader = XmlReader.Create(stream, CreateSettings()))
                {
                    xml.Load(reader);
                }
            }
            catch (XmlException ex)
            {
                throw new InvoiceImportException(Messages.F(Messages.InvalidXml, ex.Message));
            }

            XmlElement? root = xml.DocumentElement;
            if (root == null || root.LocalName != "documents")
                throw new InvoiceImportException(Messages.F(Messages.WrongRoot, root == null ? string.Empty : root.LocalName));

            var file = new RawFile { MajorVersion = ReadMajorVersion(root) };
            if (file.MajorVersion != SupportedMajorVersion)
                throw new InvoiceImportException(Messages.F(Messages.UnsupportedVersion, root.GetAttribute("version").Trim()));

            int index = 0;
            foreach (XmlNode node in root.ChildNodes)
            {
                var element = node as XmlElement;
                if (element == null || element.LocalName != "document") continue;
                file.Documents.Add(ReadDocument(element, ++index));
            }
            return file;
        }

        private static XmlReaderSettings CreateSettings()
        {
            var settings = new XmlReaderSettings { IgnoreComments = true, XmlResolver = null };
#if NETFRAMEWORK
            settings.ProhibitDtd = true;
#else
            settings.DtdProcessing = DtdProcessing.Prohibit;
#endif
            return settings;
        }

        private static int ReadMajorVersion(XmlElement root)
        {
            string version = root.GetAttribute("version").Trim();
            if (version.Length == 0) return SupportedMajorVersion;
            int dot = version.IndexOf('.');
            string major = dot < 0 ? version : version.Substring(0, dot);
            int result;
            if (!int.TryParse(major, NumberStyles.None, CultureInfo.InvariantCulture, out result))
                throw new InvoiceImportException(Messages.F(Messages.InvalidVersion, version));
            return result;
        }

        private static RawDocument ReadDocument(XmlElement element, int index)
        {
            var document = new RawDocument(index);
            foreach (XmlNode node in element.ChildNodes)
            {
                var child = node as XmlElement;
                if (child == null) continue;
                if (child.LocalName == "line")
                    document.Lines.Add(ReadLine(child));
                else
                    document.Set(child.LocalName, child.InnerText);
            }
            return document;
        }

        private static RawElement ReadLine(XmlElement element)
        {
            var line = new RawElement();
            foreach (XmlNode node in element.ChildNodes)
            {
                var child = node as XmlElement;
                if (child != null) line.Set(child.LocalName, child.InnerText);
            }
            return line;
        }
    }
}
