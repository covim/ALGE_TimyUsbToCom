using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.IO.Ports;
using System.Threading.Tasks;

namespace AlgeTimyUsb.USBtoCOM
{
    public partial class Form1 : Form
    {

        Alge.TimyUsb timyUsb;
        private SerialPort serialPort;

        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            timyUsb = new Alge.TimyUsb(this);
            timyUsb.Start();
            btnStart.Enabled = false;
            btnStop.Enabled = true;



            timyUsb.DeviceConnected += new EventHandler<Alge.DeviceChangedEventArgs>(timyUsb_DeviceConnected);
            timyUsb.DeviceDisconnected += new EventHandler<Alge.DeviceChangedEventArgs>(timyUsb_DeviceDisconnected);
            timyUsb.LineReceived += new EventHandler<Alge.DataReceivedEventArgs>(timyUsb_LineReceived);
            timyUsb.PnPDeviceAttached += new EventHandler(timyUsb_PnPDeviceAttached);
            timyUsb.PnPDeviceDetached += new EventHandler(timyUsb_PnPDeviceDetached);

            AddLogLine("Process is " + (IntPtr.Size == 8 ? "x64" : "x86"  ));

            try
            {
                comboComPorts.Items.AddRange(SerialPort.GetPortNames());
                if (comboComPorts.Items.Count > 0)
                    comboComPorts.SelectedIndex = 0;
            }
            catch { }
        }


        void timyUsb_PnPDeviceDetached(object sender, EventArgs e)
        {
            AddLogLine("Device detached");
        }

        void timyUsb_PnPDeviceAttached(object sender, EventArgs e)
        {
            AddLogLine("Device attached");
        }


        void timyUsb_LineReceived(object sender, Alge.DataReceivedEventArgs e)
        {
            //AddLogLine("Device " + e.Device.Id + " Line: " + e.Data);
            AddLogLine(e.Data);

            if (e.Data.StartsWith("PROG: "))
                ProcessProgramResponse(e.Data);

            if (serialPort != null && serialPort.IsOpen)
            {
                try
                {
                    Task.Run(() =>
                    {
                        try
                        {
                            serialPort.WriteLine(e.Data);
                            serialPort.BaseStream.Flush();
                        }
                        catch (Exception)
                        {
                            AddLogLine("COM-Port TimeOut");
                        }
                    });
                }
                catch (Exception ex)
                {
                    AddLogLine("Failed to queue write to COM: " + ex.Message);
                }
            }
        }

        private void ProcessProgramResponse(string line)
        {
            String programString = line.Substring(6);
            AddLogLine("Active program: '" + programString + "'");
        }

        void timyUsb_DeviceDisconnected(object sender, Alge.DeviceChangedEventArgs e)
        {
            AddLogLine("Device " + e.Device.Id + " disconnected, " + timyUsb.ConnectedDevicesCount + " total connected");
        }

        void timyUsb_DeviceConnected(object sender, Alge.DeviceChangedEventArgs e)
        {
            AddLogLine("Device " + e.Device.Id + " connected, " + timyUsb.ConnectedDevicesCount + " total connected");
        }

        void AddLogLine(String str)
        {
            if (InvokeRequired)
                Invoke(new Action(() => { AddLogLine(str); }));
            else
                listBox1.Items.Insert(0, str);
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            timyUsb.DeviceConnected -= new EventHandler<Alge.DeviceChangedEventArgs>(timyUsb_DeviceConnected);
            timyUsb.DeviceDisconnected -= new EventHandler<Alge.DeviceChangedEventArgs>(timyUsb_DeviceDisconnected);
            timyUsb.LineReceived -= new EventHandler<Alge.DataReceivedEventArgs>(timyUsb_LineReceived);
            timyUsb.PnPDeviceAttached -= new EventHandler(timyUsb_PnPDeviceAttached);
            timyUsb.PnPDeviceDetached -= new EventHandler(timyUsb_PnPDeviceDetached);

            try
            {
                if (serialPort != null)
                {
                    if (serialPort.IsOpen)
                        serialPort.Close();
                    serialPort.Dispose();
                    serialPort = null;
                }
            }
            catch { }
        }



        private void button2_Click(object sender, EventArgs e)
        {
            timyUsb.Start();
            btnStart.Enabled = false;
            btnStop.Enabled = true;
        }

        private void button3_Click(object sender, EventArgs e)
        {
            timyUsb.Stop();
            btnStart.Enabled = true;
            btnStop.Enabled = false;
        }


        private void listBox1_DoubleClick(object sender, EventArgs e)
        {
            var str = listBox1.SelectedItem;
            if (str != null)
                Clipboard.SetText(str.ToString());
        }

        private void btnOpenCom_Click(object sender, EventArgs e)
        {
            if (comboComPorts.SelectedItem == null)
            {
                AddLogLine("No COM port selected");
                return;
            }

            try
            {
                if (serialPort != null && serialPort.IsOpen)
                {
                    serialPort.DataReceived -= new SerialDataReceivedEventHandler(SerialPort_DataReceived);
                    serialPort.Close();
                    serialPort.Dispose();
                    serialPort = null;
                    btnOpenCom.Text = "Open COM";
                    AddLogLine("COM closed");
                    return;
                }

                serialPort = new SerialPort(comboComPorts.SelectedItem.ToString(), 9600, Parity.None, 8, StopBits.One);
                serialPort.NewLine = "\r";
                serialPort.WriteTimeout = 1000;
                serialPort.DataReceived += new SerialDataReceivedEventHandler(SerialPort_DataReceived);
                serialPort.Open();
                btnOpenCom.Text = "Close COM";
                AddLogLine("COM " + serialPort.PortName + " opened");
            }
            catch (Exception ex)
            {
                AddLogLine("COM open error: " + ex.Message);
            }
        }

        private void SerialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                string data = serialPort.ReadLine();
                AddLogLine("COM received: " + data);

                if (timyUsb != null)
                {
                    timyUsb.Send(data + "\r");
                    AddLogLine("Sent to USB: " + data);
                }
            }
            catch (Exception ex)
            {
                AddLogLine("COM read error: " + ex.Message);
            }
        }
    }
}
