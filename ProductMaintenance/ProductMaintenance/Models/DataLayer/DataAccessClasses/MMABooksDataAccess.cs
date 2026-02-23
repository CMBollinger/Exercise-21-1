using Microsoft.Data.SqlClient;
using System.Configuration;
using System.Data;

namespace ProductMaintenance.Models.DataLayer;

public class MMABooksDataAccess
{
    // the code to get the connection string
    private string connectionString => ConfigurationManager.ConnectionStrings["MMABooks"].ConnectionString;
    public Product? FindProduct(string productCode)
    {
        try
        {
            Product product = null!; // default return value

            string selectStatement =
                   "SELECT p.ProductCode, p.Description, p.UnitPrice, p.OnHandQuantity, p.Rowversion " +
                   "FROM Products AS p " +
                   "WHERE p.ProductCode = @ProductCode";
            using SqlConnection connection = new(connectionString);
            using SqlCommand selectCommand = new(selectStatement, connection);
            selectCommand.Parameters.AddWithValue("@ProductCode", productCode);
            connection.Open();

            using SqlDataReader reader = selectCommand.ExecuteReader(CommandBehavior.SingleRow & CommandBehavior.CloseConnection);

            if (reader.Read())
            {
                product = new Product
                {
                    ProductCode = reader["ProductCode"].ToString()!,
                    Description = reader["Description"].ToString()!,
                    UnitPrice = (decimal)reader["UnitPrice"],
                    OnHandQuantity = (int)reader["OnHandQuantity"],
                    Rowversion = (byte[])reader["Rowversion"]
                };
            }

            return product;
        }
        catch (SqlException ex)
        {
            throw CreateDataAccessException(ex);
        }
    }

    public void AddProduct(Product product)
    {
        try
        {
            string insertStatement =
                 "INSERT Products (ProductCode, Description, UnitPrice, OnHandQuantity) " +
                 "VALUES (@ProductCode, @Description, @UnitPrice, @OnHandQuantity)";
            using SqlConnection connection = new(connectionString);
            using SqlCommand insertCommand = new(insertStatement, connection);
            insertCommand.Parameters.AddWithValue("@ProductCode", product.ProductCode);
            insertCommand.Parameters.AddWithValue("@Description", product.Description);
            insertCommand.Parameters.AddWithValue("@UnitPrice", product.UnitPrice);
            insertCommand.Parameters.AddWithValue("@OnHandQuantity", product.OnHandQuantity);
            connection.Open();
            insertCommand.ExecuteNonQuery();
            int count = insertCommand.ExecuteNonQuery();

            if (count > 0)
            {
                insertCommand.CommandText = "SELECT IDENT_CURRENT('Products') FROM Products";
                product.ProductCode = insertCommand.ExecuteScalar().ToString()!;
                Reload(product);
            }

        }
        catch (SqlException ex)
        {
            throw CreateDataAccessException(ex);
        }
    }

    private string Reload(Product product)
    {
        Product current = FindProduct(product.ProductCode)!;
        if (current == null)
        {
            return "Deleted";
        }

        else if (!current.Rowversion.SequenceEqual(product.Rowversion))
        {
            product.Description = current.Description;
            product.UnitPrice = current.UnitPrice;
            product.OnHandQuantity = current.OnHandQuantity;
            product.Rowversion = current.Rowversion;
            return "Updated";
        }
        else
        {
            return "Current";
        }
    }
    public void UpdateProduct(Product product)
    {
        try
        {
            string updateStatement =
                 "UPDATE Products SET " +
                 "Description = @Description, UnitPrice = @UnitPrice, " +
                 "OnHandQuantity = @OnHandQuantity " +
                 "WHERE ProductCode = @ProductCode AND Rowversion = @Rowversion";

            using SqlConnection connection = new(connectionString);
            using SqlCommand updateCommand = new(updateStatement, connection);
            updateCommand.Parameters.AddWithValue("@Description", product.Description);
            updateCommand.Parameters.AddWithValue("@UnitPrice", product.UnitPrice);
            updateCommand.Parameters.AddWithValue("@OnHandQuantity", product.OnHandQuantity);
            updateCommand.Parameters.AddWithValue("@ProductCode", product.ProductCode);
            updateCommand.Parameters.AddWithValue("@Rowversion", product.Rowversion);
            connection.Open();
            int count = updateCommand.ExecuteNonQuery();

            string status = Reload(product);
            if (count == 0)
            {
                throw CreateConcurrencyException(status);
            }
        }
        catch (SqlException ex)
        {
            throw CreateDataAccessException(ex);
        }
    }

    public void RemoveProduct(Product product)
    {
        try
        {
            string deleteStatement =
                 "DELETE FROM Products " +
                 "WHERE ProductCode = @ProductCode AND Rowversion = @Rowversion";
            using SqlConnection connection = new(connectionString);
            using SqlCommand command = new(deleteStatement, connection);
            command.Parameters.AddWithValue("@ProductCode", product.ProductCode);
            command.Parameters.AddWithValue("@Rowversion", product.Rowversion);
            connection.Open();
            int count = command.ExecuteNonQuery();
        }
        catch (SqlException ex)
        {
            throw CreateDataAccessException(ex);
        }
    }

    private DataAccessException CreateConcurrencyException(string status)
    {
        string msg = "";
        if (status.ToLower() == "deleted")
            msg = "Another user has deleted that record.";
        else
            msg = "Another user has updated that record.\n" +
            "The current database values will be displayed.";

        return new DataAccessException(msg, "Concurrency Error");
    }

    private DataAccessException CreateDataAccessException(SqlException ex)
    {
        string msg = "";
        foreach (SqlError error in ex.Errors)
        {
            msg += $"ERROR CODE {error.Number}: {error.Message}\n";
        }

        return new DataAccessException(msg, "Database Error");
    }



     public void SimulateConcurrentUpdate(string productCode)
    {
        UpdateProduct(new Product
        {
            ProductCode = productCode,
            Description = "Simulated Update",
            UnitPrice = 0,
            OnHandQuantity = -1,
            Rowversion = new byte[] { 0 }
        });

        using SqlConnection connection = new(connectionString);
        string updateStatement =
             "UPDATE Products SET Description = 'Simulated Update' " +
             "WHERE ProductCode = @ProductCode";
        using SqlCommand updateCommand = new(updateStatement, connection);
        updateCommand.Parameters.AddWithValue("@ProductCode", productCode);
        updateCommand.Parameters.AddWithValue("@OnHandQuantity", "-1");
        connection.Open();
        updateCommand.ExecuteNonQuery();
    }
}

