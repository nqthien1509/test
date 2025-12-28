import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:http/http.dart' as http;
import 'package:intl/intl.dart';

class PayDebtScreen extends StatefulWidget {
  final String customerId;
  final String storeId;
  final double currentDebt;

  const PayDebtScreen({
    super.key,
    required this.customerId,
    required this.storeId,
    required this.currentDebt,
  });

  @override
  State<PayDebtScreen> createState() => _PayDebtScreenState();
}

class _PayDebtScreenState extends State<PayDebtScreen> {
  final _amountController = TextEditingController();
  bool _isLoading = false;

  Future<void> _submitPayment() async {
    final amount = double.tryParse(_amountController.text);
    if (amount == null || amount <= 0) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text("Vui lòng nhập số tiền hợp lệ")),
      );
      return;
    }

    if (amount > widget.currentDebt) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text("Số tiền trả không được lớn hơn nợ hiện tại"),
        ),
      );
      return;
    }

    setState(() => _isLoading = true);

    // URL API (Nhớ đổi IP nếu chạy máy thật)
    final url = Uri.parse("http://10.0.2.2:5103/api/Customers/pay-debt");

    try {
      final response = await http.post(
        url,
        headers: {"Content-Type": "application/json"},
        body: jsonEncode({
          "customerId": widget.customerId,
          "storeId": widget.storeId,
          "amount": amount,
        }),
      );

      if (response.statusCode == 200) {
        if (mounted) {
          ScaffoldMessenger.of(
            context,
          ).showSnackBar(const SnackBar(content: Text("Trả nợ thành công!")));
          Navigator.pop(
            context,
            true,
          ); // Trả về true để màn hình trước load lại
        }
      } else {
        if (mounted) {
          ScaffoldMessenger.of(
            context,
          ).showSnackBar(SnackBar(content: Text("Lỗi: ${response.body}")));
        }
      }
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(
          context,
        ).showSnackBar(SnackBar(content: Text("Lỗi kết nối: $e")));
      }
    } finally {
      setState(() => _isLoading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final currencyFormat = NumberFormat("#,##0", "vi_VN");

    return Scaffold(
      appBar: AppBar(title: const Text("Thanh toán nợ")),
      body: Padding(
        padding: const EdgeInsets.all(16.0),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              "Nợ hiện tại: ${currencyFormat.format(widget.currentDebt)} đ",
              style: const TextStyle(
                fontSize: 18,
                fontWeight: FontWeight.bold,
                color: Colors.red,
              ),
            ),
            const SizedBox(height: 20),
            TextField(
              controller: _amountController,
              keyboardType: TextInputType.number,
              decoration: const InputDecoration(
                labelText: "Nhập số tiền khách trả",
                border: OutlineInputBorder(),
                suffixText: "VNĐ",
              ),
            ),
            const SizedBox(height: 20),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton(
                onPressed: _isLoading ? null : _submitPayment,
                style: ElevatedButton.styleFrom(
                  backgroundColor: Colors.green,
                  foregroundColor: Colors.white,
                ),
                child: _isLoading
                    ? const CircularProgressIndicator(color: Colors.white)
                    : const Text("XÁC NHẬN THANH TOÁN"),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
