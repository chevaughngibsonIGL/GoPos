using System;
using System.CodeDom;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PinPad
{
  public interface IPinPad
  {
    uint ProductID { get; }
    uint VendorID { get; }
    string ProductName {  get; }
    string GetUserPhoneInput(int? timeOut = null);
    bool GetUserPhoneConfirmation(int timeOut, string phoneNumber, string amount);
    bool IsCommunicationGood();
    bool WaitOnResponse(long timeOutSecs = 0);
    char CalculateChecksum(string data);
  }
}
