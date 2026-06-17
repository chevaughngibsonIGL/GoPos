using System;
using System.Runtime.Serialization;
using System.IO.Ports;
using System.Collections;

namespace EzTopup.Ecr.Client.Objects
{
    [Serializable()]
    public class ConfigObject : ISerializable
    {

        // Fields...
        private string _ComPort;
        private int? _BaudRate;
        private int? _DataBits;
        private StopBits? _StopBit;
        private Parity? _Parity;

        /**
         * @Deprecated: moved to StoreConfig
         * 
        private int? _PinPadTimeOut;
        private string _MerchantID;
        private string _GUID;
        private string _BranchID;
        private string _BranchName;
        private string _LaneNumber;
        private string _SupervisorID;
        private string _SupervisorPassword;
        private string _SupervisorName;
        private string _ServiceURL;
        private bool _IsSessionActive = false;
        private bool _hasConfirmationPrompt = true;
        */

        public ConfigObject() 
        {
            this._ComPort = null;
            this._BaudRate = null;
            this._DataBits = null;
            this._StopBit = null;
            this._Parity = null;
            
            /**
             * @Depcrecated: moved to StoreConfig
             * 
            this._PinPadTimeOut = null;
            this._MerchantID = null;
            this._GUID = null;
            this._BranchID = null;
            this._BranchName = null;
            this._LaneNumber = null;
            this._SupervisorID = null;
            this._SupervisorPassword = null;
            this._SupervisorName = null;
            this._ServiceURL = null;
            this._IsSessionActive = false;
            this._hasConfirmationPrompt = true;
            */

        } 

        public ConfigObject(SerializationInfo info, StreamingContext sctx)
        {
            this._ComPort = (string)info.GetValue("ComPort", typeof(string));
            this._BaudRate = (int?)info.GetValue("BaudRate", typeof(int?));
            this._DataBits = (int?)info.GetValue("DataBits", typeof(int?));
            this._StopBit = (StopBits?)info.GetValue("StopBit", typeof(StopBits?));
            this._Parity = (Parity?)info.GetValue("ParityFlag", typeof(Parity?));
          
            /**
             * @Deprecated: moved to app.config
             * 
            this._PinPadTimeOut = (int?)info.GetValue("PinPadTimeOut", typeof(int?));
            this._MerchantID = (string)info.GetValue("MerchantID", typeof(string));
            this._GUID = (string)info.GetValue("GUID", typeof(string));
            this._BranchID = (string)info.GetValue("BranchID", typeof(string));
            this._BranchName = (string)info.GetValue("BranchName", typeof(string));
            this._LaneNumber = (string)info.GetValue("LaneNumber", typeof(string));
            this._SupervisorID = (string)info.GetValue("SupervisorID", typeof(string));
            this._SupervisorPassword = (string)info.GetValue("SupervisorPassword", typeof(string));
            this._SupervisorName = (string)info.GetValue("SupervisorName", typeof(string));
            this._ServiceURL = (string)info.GetValue("ServiceURL", typeof(string));
            this._IsSessionActive = (bool)info.GetValue("IsSessionActive", typeof(bool));
            this._hasConfirmationPrompt = (bool)info.GetValue("HasConfirmationPrompt", typeof(bool));
            */
        }


        public void GetObjectData(SerializationInfo info, StreamingContext sctx)
        {
            info.AddValue("ComPort", this._ComPort);
            info.AddValue("BaudRate", this._BaudRate);
            info.AddValue("DataBits", this._DataBits);
            info.AddValue("StopBit", this._StopBit);
            info.AddValue("ParityFlag", this._Parity);
            
            /**
             * @Deprecated: moved to app.config
             * 
            info.AddValue("PinPadTimeOut", this._PinPadTimeOut);
            info.AddValue("MerchantID", this._MerchantID);
            info.AddValue("GUID", this._GUID);
            info.AddValue("BranchID", this._BranchID);
            info.AddValue("BranchName", this._BranchName);
            info.AddValue("LaneNumber", this._LaneNumber);
            info.AddValue("SupervisorID", this._SupervisorID);
            info.AddValue("SupervisorPassword", this._SupervisorPassword);
            info.AddValue("SupervisorName", this._SupervisorName);
            info.AddValue("ServiceURL", this._ServiceURL);
            info.AddValue("IsSessionActive", this._IsSessionActive);
            info.AddValue("HasConfirmationPrompt", this._hasConfirmationPrompt);
            */
        }


        #region System Settings

        #region ComPort Settings
        public string ComPort
        {
            get { return _ComPort; }
            set { _ComPort = value; }
        }

        public int? BaudRate
        {
            get { return _BaudRate; }
            set { _BaudRate = value; }
        }


        public int? DataBits
        {
            get { return _DataBits; }
            set { _DataBits = value; }
        }

        public StopBits? StopBit
        {
            get { return _StopBit; }
            set { _StopBit = value; }
        }

        public Parity? ParityFlag
        {
            get { return _Parity; }
            set { _Parity = value; }
        }


        /**
         * @Deprecated: moved to StoreConfig
         * 
        public int? PinPadTimeOut
        {
            get { return _PinPadTimeOut; }
            set { _PinPadTimeOut = value; }
        }

        public bool HasConfirmationPrompt
        {
            get { return _hasConfirmationPrompt; }
            set { _hasConfirmationPrompt = value; }
        }
        #endregion


        #region Merchant Account Settings

        public string MerchantID
        {
            get { return _MerchantID; }
            set { _MerchantID = value; }
        }


        public string BranchID
        {
            get { return _BranchID; }
            set { _BranchID = value; }
        }

        public string BranchName
        {
            get { return _BranchName; }
            set { _BranchName = value; }
        }


        public string LaneNumber
        {
            get { return _LaneNumber; }
            set { _LaneNumber = value; }
        }
        */
        

        #endregion


        #region Service Settings

        /**
         * @Deprecated: not needed anymore
         * 
        public string ServiceURL
        {
            get { return _ServiceURL; }
            set { _ServiceURL = value; }
        }

        public string GUID
        {
            get { return _GUID; }
            set { _GUID = value; }
        }
         */ 
        #endregion

        #endregion



        #region Terminal Account Settings

        /**
         * @Deprecated: moved StoreConfig
         * 
        public string TerminalID
        {
            get { return _SupervisorID; }
            set { _SupervisorID = value; }
        }

        public string TerminalPassword
        {
            get { return _SupervisorPassword; }
            set { _SupervisorPassword = value; }
        }

        public string TerminalName
        {
            get { return _SupervisorName; }
            set { _SupervisorName = value; }
        }

        public bool IsSessionActive
        {
            get { return _IsSessionActive; }
            set { _IsSessionActive = value; }
        }
        */ 
        #endregion
    }//class
}
