using System.Text;

namespace ORIO.Simulator;

public static class SamplePayloads
{
    /// <summary>
    /// Máy 1 (ASTM E1394 - STX/ETX): có cả Patient ID (PAT-9988) và Sample ID (000xxxxx) để kiểm chứng lấy đúng Sample ID.
    /// </summary>
    public static byte[] BuildAstmSample(string sampleId, string patientId)
    {
        string body =
            $"1H|\\^&|||ROCHE-COBAS^SIM|||||HOST||P|1\r" +
            $"2P|1||{patientId}||NGUYEN^VAN A\r" +
            $"3O|1|{sampleId}||^^^TSH|R\r" +
            $"4R|1|^^^TSH|2.45|uIU/mL\r" +
            $"5L|1|N\r";

        byte[] content = Encoding.ASCII.GetBytes(body);
        byte[] packet = new byte[content.Length + 2];
        packet[0] = 0x02; // STX
        Buffer.BlockCopy(content, 0, packet, 1, content.Length);
        packet[^1] = 0x03; // ETX
        return packet;
    }

    /// <summary>
    /// Máy 2 (HL7 v2.x - CRLF): phân biệt rõ PID-3 (Patient ID) và OBR-3 (Sample ID).
    /// </summary>
    public static byte[] BuildHl7Sample(string sampleId, string patientId)
    {
        string msg =
            $"MSH|^~\\&|SYSMEX|LAB|ORIO|HOSP|20261216101500||ORU^R01|MSG001|P|2.5\r" +
            $"PID|1||{patientId}||TRAN^THI B\r" +
            $"OBR|1||{sampleId}|CBC^Complete Blood Count\r" +
            $"OBX|1|NM|WBC||6.8|10^9/L\r\n";

        return Encoding.UTF8.GetBytes(msg);
    }

    /// <summary>
    /// Máy 3 (Custom Text - CRLF): bản tin có nhiều dãy số gây nhiễu, chỉ lấy đúng trường SID=...
    /// </summary>
    public static byte[] BuildCustomTextSample(string sampleId)
    {
        string msg = $"SEQ=991204;RACK=04;POS=12;SID={sampleId};GLU=5.2;LOT=88776655\r\n";
        return Encoding.ASCII.GetBytes(msg);
    }

    /// <summary>
    /// Bản tin thiếu ID hoặc lỗi cấu trúc để kiểm chứng ORIO gắn trạng thái Unparsed, không tự suy đoán.
    /// </summary>
    public static byte[] BuildMalformedAstm()
    {
        byte[] content = Encoding.ASCII.GetBytes("1H|\\^&|||ROCHE-COBAS\r2R|1|^^^GLU|99988877|mmol/L\r");
        byte[] packet = new byte[content.Length + 2];
        packet[0] = 0x02;
        Buffer.BlockCopy(content, 0, packet, 1, content.Length);
        packet[^1] = 0x03;
        return packet;
    }
}
