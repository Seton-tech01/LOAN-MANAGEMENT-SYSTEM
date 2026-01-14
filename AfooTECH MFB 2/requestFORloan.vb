Imports MySql.Data.MySqlClient
Public Class requestFORloan
    Dim reader As MySqlDataReader
    Dim command As MySqlCommand
    Dim query As String
    Private Sub close_btn_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles close_btn.Click
        Me.Close()
        Overlay.Close()
    End Sub

    Private Sub submit_btn_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles submit_btn.Click
        Dim connection = Functions.connection

        ' Basic validation
        If String.IsNullOrWhiteSpace(loan_amount_txt.Text) OrElse loan_duration_txt.SelectedItem Is Nothing Then
            MessageBox.Show("ERROR! All fields are required", "Bank Application Software", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        End If

        ' Get system settings
        Dim result = Functions.system_settings
        Dim minimum_account_balance = Double.Parse(result.item1)
        Dim maximum_loan_amount = Double.Parse(result.item2)
        Dim minimum_loan_amount = Double.Parse(result.item3)
        Dim maximum_duration = Int32.Parse(result.item4)

        ' Get customer profile
        result = Functions.getCustomerProfile(UserLogin.login_customer_id)

        Dim selectedLoanId As Integer = Convert.ToInt32(loanType.SelectedValue)
        If selectedLoanId = 0 Then
            MessageBox.Show("Please select a valid loan type")
            Return
        End If

        Dim loantypetab = Functions.getLoanTypeDetails(selectedLoanId)
        If loantypetab Is Nothing Then
            MessageBox.Show("Loan type not found in database.")
            Return
        End If

        ' Loan info from DB
        Dim dbloanInterest = loantypetab.Item2
        Dim dbloanDuration = loantypetab.Item3
        Dim loan_rate = loantypetab.Item2

        ' Customer info
        Dim account_balance = Double.Parse(result.item4)
        Dim loan_balance = Double.Parse(result.item5)

        ' User input
        Dim loan_amount = Decimal.Parse(loan_amount_txt.Text)
        Dim loan_duration As Integer = Convert.ToInt32(loan_duration_txt.SelectedItem)

        ' Business rules
        If loan_balance > 1 Then
            MessageBox.Show("ERROR! You're not eligible to request for this loan this time, you have " & loan_balance.ToString("N2") & " loan_balance left. Kindly pay to request for another!", "Bank Application Software", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        ElseIf loan_duration > dbloanDuration Then
            MessageBox.Show("ERROR! Maximum of " & dbloanDuration.ToString & " duration is required to get this loan!", "Bank Application Software", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        ElseIf account_balance < minimum_account_balance Then
            MessageBox.Show("ERROR! You're not eligible to request for this loan due to low balance. Minimum of " & minimum_account_balance.ToString("N2") & " required to get this loan!", "Bank Application Software", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        ElseIf loan_amount > maximum_loan_amount Then
            MessageBox.Show("ERROR! Maximum of " & maximum_loan_amount.ToString("N2") & " is required", "Bank Application Software", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        ElseIf loan_amount < minimum_loan_amount Then
            MessageBox.Show("ERROR! Minimum of " & minimum_loan_amount.ToString("N2") & " is required", "Bank Application Software", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        ElseIf loan_duration > maximum_duration Then
            MessageBox.Show("ERROR! Maximum of " & maximum_duration & " months is required", "Bank Application Software", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        End If

        ' Generate loan id
        Dim loan_id = "LN" & Now.ToString("yyyyMMddss") & Functions.countId("LN")

        ' Insert into loan_tab
        connection.Open()
        Dim query = "INSERT INTO `loan_tab`(`customer_id`, `loan_id`, `loan_amount`, `loan_type_id`, `loan_duration`, `loan_rate`, `created_time`) VALUES(@customer_id, @loan_id, @loan_amount, @loan_type_id, @loan_duration, @loan_rate, NOW())"
        Dim command As New MySqlCommand(query, connection)
        command.Parameters.AddWithValue("@customer_id", UserLogin.login_customer_id)
        command.Parameters.AddWithValue("@loan_id", loan_id)
        command.Parameters.AddWithValue("@loan_type_id", selectedLoanId)
        command.Parameters.AddWithValue("@loan_amount", loan_amount)
        command.Parameters.AddWithValue("@loan_duration", loan_duration)
        command.Parameters.AddWithValue("@loan_rate", loan_rate)
        Dim reader = command.ExecuteReader
        connection.Close()

        ' Update customer loan balance
        connection.Open()
        query = "UPDATE customer_account_tab SET loan_balance=@loan_balance WHERE customer_id=@customer_id"
        command = New MySqlCommand(query, connection)
        command.Parameters.AddWithValue("@loan_balance", loan_amount)
        command.Parameters.AddWithValue("@customer_id", UserLogin.login_customer_id)
        reader = command.ExecuteReader
        connection.Close()

        ' Build repayment schedule
        Dim amount_borrowed As Decimal = loan_amount
        Dim repay_month As Integer = loan_duration
        Dim amount_return_monthly As Decimal = amount_borrowed / repay_month
        Dim remaining_balance As Decimal = amount_borrowed
        Dim total_monthly_return As Decimal
        Dim interest As Decimal
        Dim initial_loan_date As Date = Date.Now

        For month As Integer = 1 To repay_month
            interest = (loan_rate / 100) * remaining_balance
            total_monthly_return = amount_return_monthly + interest
            Dim loan_date As Date = DateAdd(DateInterval.Month, month - 1, initial_loan_date)

            connection.Open()
            query = "INSERT INTO loan_schedule_tab (month, principal, repayment, interest, monthly_repayment, loan_date, loan_id) VALUES (@month, @principal, @repayment, @interest, @monthly_repayment, @loan_date, @loan_id)"
            command = New MySqlCommand(query, connection)
            command.Parameters.AddWithValue("@month", month)
            command.Parameters.AddWithValue("@principal", remaining_balance)
            command.Parameters.AddWithValue("@repayment", amount_return_monthly)
            command.Parameters.AddWithValue("@interest", interest)
            command.Parameters.AddWithValue("@monthly_repayment", total_monthly_return)
            command.Parameters.AddWithValue("@loan_date", loan_date.ToString("yyyy-MM-dd"))
            command.Parameters.AddWithValue("@loan_id", loan_id)
            reader = command.ExecuteReader
            connection.Close()

            remaining_balance -= amount_return_monthly
        Next

        MessageBox.Show("SUCCESS! Loan Application Successfully Saved", "Bank Application Software", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Functions.loanClearFunction()
        UserDashboard.UserDashboard()
    End Sub

    Private Sub loanType_SelectedIndexChanged(ByVal sender As Object, ByVal e As EventArgs) Handles loanType.SelectedIndexChanged
        ' Get selected loan_type_id from the first combo box
        If loanType.SelectedValue Is Nothing Then Exit Sub

        Dim selectedLoanTypeId As String = loanType.SelectedValue.ToString()
        Dim loanInfo = getLoanTypeInterest(selectedLoanTypeId)

        If loanInfo IsNot Nothing Then
            Dim maxDuration As Integer = loanInfo.Item3 ' duration from DB

            ' Build a new list of durations
            Dim durations As New List(Of Integer)
            For i As Integer = 1 To maxDuration
                durations.Add(i)
            Next

            ' Rebind the ComboBox instead of using Items.Add
            loan_duration_txt.DataSource = Nothing     ' break old binding
            loan_duration_txt.DataSource = durations   ' new binding

            ' Optionally select the first item automatically
            If loan_duration_txt.Items.Count > 0 Then
                loan_duration_txt.SelectedIndex = 0
            End If
        Else
            ' no record found – clear combo box
            loan_duration_txt.DataSource = Nothing
        End If
    End Sub


    Private Sub clear_btn_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles clear_btn.Click
        Functions.loanClearFunction()
    End Sub

    Private Sub loan_amount_txt_KeyPress(ByVal sender As Object, ByVal e As KeyPressEventArgs)
        Functions.RestrictToWholenumber(sender, e)
    End Sub

    Private Sub loan_duration_txt_KeyPress(ByVal sender As Object, ByVal e As KeyPressEventArgs) Handles loan_amount_txt.KeyPress
        Functions.RestrictToWholenumber(sender, e)
    End Sub

    Private Sub loan_amount_txt_TextChanged(ByVal sender As System.Object, ByVal e As System.EventArgs)

    End Sub

  
    Private Sub requestFORloan_Load(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles MyBase.Load
        Functions.getLoanType()
        Functions.getLoanDurationType()

    End Sub
End Class