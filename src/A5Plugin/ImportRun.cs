using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using ApskaitaObjects.Documents;
using Csla;
using Sors.Apskaita5.Import;
using Sors.Apskaita5.Import.Mapping;
using ApplicationContext = Csla.ApplicationContext;

namespace Sors.Apskaita5.Plugin
{
    /// <summary>
    /// Follows a file from the adapter into Apskaita5's import command, which the dialog runs after it
    /// has set the base-currency sums. CSLA announces the command before running it, on whichever thread
    /// the dialog uses, which is the only moment the plugin can check and correct those sums. It is also
    /// after "Importuoti?", so counterparty cards made then are not left behind by a "no".
    /// </summary>
    internal static class ImportRun
    {
        // AccDataAccessLayer.ProjectConstants, not public
        private const string TransactionKey = "TransComm";
        private const string TransactionStatementsKey = "TransList";

        private static List<InvoiceInfo.InvoiceInfo>? _pending;
        private static InvoiceDirection _direction;
        private static SynchronizationContext? _dialogThread;

        private static bool TransactionIsOpen
        {
            get { return ApplicationContext.LocalContext.Contains(TransactionKey); }
        }

        /// <summary>Everything saved inside a transaction another operation left open is lost on exit, so stop.</summary>
        public static void RequireCleanSession()
        {
            if (TransactionIsOpen) throw new InvoiceImportException(Messages.TransactionLeftOpen);
        }

        public static void Follow(List<InvoiceInfo.InvoiceInfo> invoices, InvoiceDirection direction)
        {
            // the dialog sets every invoice's rate, so a zero means it has not got there yet
            foreach (InvoiceInfo.InvoiceInfo invoice in invoices) invoice.CurrencyRate = 0;
            _pending = invoices;
            _direction = direction;
            _dialogThread = SynchronizationContext.Current;
            DataPortal.DataPortalInvoke -= OnDataPortalInvoke;
            DataPortal.DataPortalInvoke += OnDataPortalInvoke;
        }

        private static void OnDataPortalInvoke(DataPortalEventArgs e)
        {
            List<InvoiceInfo.InvoiceInfo>? invoices = _pending;
            if (invoices == null || invoices.Exists(invoice => invoice.CurrencyRate == 0) || !IsImport()) return;

            _pending = null;
            DataPortal.DataPortalInvoke -= OnDataPortalInvoke;
            BaseCurrencyTotals.Reconcile(invoices);
            HostChecks.RunWithRates(invoices, _direction);
            Application.Idle -= OnIdleAfterImport;
            Application.Idle += OnIdleAfterImport;

            int cards = CounterpartyCards.CreateShared(invoices, _direction);
            if (cards > 0 && _dialogThread != null) _dialogThread.Post(delegate { ReportCardsWhenIdle(cards); }, null);
        }

        // Application.Idle is per thread and does not fire while Apskaita5's own message is open
        private static void ReportCardsWhenIdle(int cards)
        {
            EventHandler? report = null;
            report = delegate
            {
                Application.Idle -= report;
                MessageBox.Show(Messages.F(Messages.CounterpartiesCreated, cards), "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            Application.Idle += report;
        }

        // the event does not say what is about to run, and after a "no" to "Importuoti?" it is not the import
        private static bool IsImport()
        {
            foreach (StackFrame frame in new StackTrace(false).GetFrames())
            {
                Type? caller = frame.GetMethod().DeclaringType;
                if (caller == typeof(ImportInvoicesReceivedCommand) || caller == typeof(ImportInvoicesMadeCommand)) return true;
            }
            return false;
        }

        /// <summary>
        /// When Apskaita5 refuses the first invoice before running any SQL, its SQLite rollback fails and
        /// leaves the transaction open. Everything entered afterwards, in any window, then looks saved but
        /// is gone when the program closes. An idle UI thread is in no transaction, so an open one is that.
        /// </summary>
        private static void OnIdleAfterImport(object? sender, EventArgs e)
        {
            Application.Idle -= OnIdleAfterImport;
            if (!TransactionIsOpen) return;

            var command = ApplicationContext.LocalContext[TransactionKey] as IDbCommand;
            ApplicationContext.LocalContext.Remove(TransactionKey);
            ApplicationContext.LocalContext.Remove(TransactionStatementsKey);
            if (command == null) return;

            IDbConnection connection = command.Connection;
            try
            {
                if (command.Transaction != null) command.Transaction.Rollback();
            }
            catch (Exception)
            {
                // closing the connection below drops the transaction too
            }
            if (connection != null) connection.Dispose();
            command.Dispose();
        }
    }
}
