namespace ECommerceApp
{
    internal class Program
    {
        
            // Shared DbContext - created ONCE, here, so every function below reuses
            // the exact same instance instead of each function opening its own.
            static AppDbContext context = new AppDbContext();

            // Shared login state - 0 means "nobody is logged in".
            // Set by Login(), read by any function that requires a logged-in user,
            // reset back to 0 by Logout().
            static int loggedInUserId = 0;

            static void Main(string[] args)
            {
                bool exitApp = false;
                while (!exitApp)
                {
                    Console.WriteLine("\n===== E-Commerce Console App =====");
                    Console.WriteLine(" 1. Register New User");
                    Console.WriteLine(" 2. Login");
                    Console.WriteLine(" 3. Add New Category");
                    Console.WriteLine(" 4. Add New Product");
                    Console.WriteLine(" 5. View All Products");
                    Console.WriteLine(" 6. Place an Order");
                    Console.WriteLine(" 7. View My Orders");
                    Console.WriteLine(" 8. View Order Details");
                    Console.WriteLine(" 9. Add a Review for an Order");
                    Console.WriteLine("10. View All Reviews for a Product");
                    Console.WriteLine("11. Logout");
                    Console.WriteLine(" 0. Exit");
                    Console.Write("Enter your choice: ");

                    int choice;
                    try
                    {
                        choice = int.Parse(Console.ReadLine());
                    }
                    catch (Exception)
                    {
                        Console.WriteLine("Invalid input. Please enter a number.");
                        continue;
                    }

                    switch (choice)
                    {
                        case 1: RegisterUser(); break;
                        case 2: Login(); break;
                        case 3: AddCategory(); break;
                        case 4: AddProduct(); break;
                        case 5: ViewAllProducts(); break;
                        case 6: PlaceOrder(); break;
                        case 7: ViewMyOrders(); break;
                        case 8: ViewOrderDetails(); break;
                        case 9: AddReview(); break;
                        case 10: ViewReviewsForProduct(); break;
                        case 11: Logout(); break;
                        case 0:
                            exitApp = true;
                            Console.WriteLine("Goodbye!");
                            break;
                        default:
                            Console.WriteLine("Invalid option.");
                            break;
                    }
                }
            }

            // ===================== FUNCTIONS =====================
            // Every function below talks to the console itself AND uses the
            // shared "context" field declared above - never create a new
            // AppDbContext() inside any of these functions.

            static void RegisterUser()
            {
                Console.Write("Enter your name: ");
                string name = Console.ReadLine();

                Console.Write("Enter your email: ");
                string email = Console.ReadLine();

                if (context.Users.Any(u => u.Email == email))
                {
                    Console.WriteLine("A user with that email already exists.");
                    return;
                }

                Console.Write("Enter your password: ");
                string password = Console.ReadLine();

                var user = new User
                {
                    Name = name,
                    Email = email,
                    PasswordHash = password, // NOTE: stored in plain text for demo purposes only - hash in a real app
                    CreatedAt = DateTime.Now
                };

                context.Users.Add(user);
                context.SaveChanges();

                Console.WriteLine($"User registered successfully with Id {user.Id}.");
            }

            static void Login()
            {
                Console.Write("Email: ");
                string email = Console.ReadLine();

                Console.Write("Password: ");
                string password = Console.ReadLine();

                var user = context.Users.FirstOrDefault(u => u.Email == email && u.PasswordHash == password);

                if (user != null)
                {
                    loggedInUserId = user.Id;
                    Console.WriteLine($"Welcome back, {user.Name}!");
                }
                else
                {
                    Console.WriteLine("Invalid email or password.");
                }
            }

            static void AddCategory()
            {
                Console.Write("Category name: ");
                string name = Console.ReadLine();

                var category = new Category { Name = name };
                context.Categories.Add(category);
                context.SaveChanges();

                Console.WriteLine($"Category '{category.Name}' added with Id {category.Id}.");
            }

            static void AddProduct()
            {
                if (!context.Categories.Any())
                {
                    Console.WriteLine("No categories exist yet. Add a category first.");
                    return;
                }

                Console.WriteLine("Available categories:");
                foreach (var c in context.Categories)
                    Console.WriteLine($"  [{c.Id}] {c.Name}");

                Console.Write("Product name: ");
                string name = Console.ReadLine();

                Console.Write("Price: ");
                if (!decimal.TryParse(Console.ReadLine(), out decimal price) || price < 0)
                {
                    Console.WriteLine("Invalid price.");
                    return;
                }

                Console.Write("Category Id: ");
                if (!int.TryParse(Console.ReadLine(), out int categoryId))
                {
                    Console.WriteLine("Invalid category Id.");
                    return;
                }

                var category = context.Categories.Find(categoryId);
                if (category == null)
                {
                    Console.WriteLine("That category Id doesn't exist.");
                    return;
                }

                var product = new Product { Name = name, Price = price, CategoryId = categoryId };
                context.Products.Add(product);
                context.SaveChanges();

                Console.WriteLine($"Product '{product.Name}' added with Id {product.Id}.");
            }

            static void ViewAllProducts()
            {
                Console.Write("Filter by category Id (leave blank for all): ");
                string input = Console.ReadLine();

                IQueryable<Product> query = context.Products.Include(p => p.Category);

                if (!string.IsNullOrWhiteSpace(input))
                {
                    if (!int.TryParse(input, out int categoryId))
                    {
                        Console.WriteLine("Invalid category Id.");
                        return;
                    }
                    query = query.Where(p => p.CategoryId == categoryId);
                }

                var products = query.ToList();

                if (!products.Any())
                {
                    Console.WriteLine("No products found.");
                    return;
                }

                foreach (var p in products)
                    Console.WriteLine($"[{p.Id}] {p.Name} - ${p.Price} ({p.Category.Name})");
            }

            static void PlaceOrder()
            {
                if (loggedInUserId == 0)
                {
                    Console.WriteLine("You must be logged in to place an order.");
                    return;
                }

                var products = context.Products.ToList();
                if (!products.Any())
                {
                    Console.WriteLine("No products available.");
                    return;
                }

                Console.WriteLine("Available products:");
                foreach (var p in products)
                    Console.WriteLine($"[{p.Id}] {p.Name} - ${p.Price}");

                var order = new Order { UserId = loggedInUserId, OrderDate = DateTime.Now };

                bool addingMore = true;
                while (addingMore)
                {
                    Console.Write("Enter product Id to add (0 to finish): ");
                    if (!int.TryParse(Console.ReadLine(), out int productId))
                    {
                        Console.WriteLine("Invalid input.");
                        continue;
                    }
                    if (productId == 0)
                    {
                        addingMore = false;
                        continue;
                    }

                    var product = products.FirstOrDefault(p => p.Id == productId);
                    if (product == null)
                    {
                        Console.WriteLine("Invalid product Id.");
                        continue;
                    }

                    Console.Write("Quantity: ");
                    if (!int.TryParse(Console.ReadLine(), out int quantity) || quantity <= 0)
                    {
                        Console.WriteLine("Invalid quantity.");
                        continue;
                    }

                    // If the product was already added, bump its quantity instead of a duplicate row
                    var existingLine = order.OrderProducts.FirstOrDefault(op => op.ProductId == productId);
                    if (existingLine != null)
                        existingLine.Quantity += quantity;
                    else
                        order.OrderProducts.Add(new OrderProduct { ProductId = productId, Quantity = quantity });

                    Console.WriteLine($"Added {quantity} x {product.Name}.");
                }

                if (!order.OrderProducts.Any())
                {
                    Console.WriteLine("No products selected. Order cancelled.");
                    return;
                }

                context.Orders.Add(order);
                context.SaveChanges();

                Console.WriteLine($"Order #{order.Id} placed successfully.");
            }

            static void ViewMyOrders()
            {
                if (loggedInUserId == 0)
                {
                    Console.WriteLine("You must be logged in to view your orders.");
                    return;
                }

                var orders = context.Orders
                    .Where(o => o.UserId == loggedInUserId)
                    .ToList();

                if (!orders.Any())
                {
                    Console.WriteLine("You have no orders yet.");
                    return;
                }

                foreach (var o in orders)
                    Console.WriteLine($"Order #{o.Id} - placed on {o.OrderDate}");
            }

            static void ViewOrderDetails()
            {
                Console.Write("Enter order Id: ");
                if (!int.TryParse(Console.ReadLine(), out int orderId))
                {
                    Console.WriteLine("Invalid Id.");
                    return;
                }

                var order = context.Orders
                    .Include(o => o.OrderProducts).ThenInclude(op => op.Product)
                    .Include(o => o.Review)
                    .FirstOrDefault(o => o.Id == orderId);

                if (order == null)
                {
                    Console.WriteLine("Order not found.");
                    return;
                }

                Console.WriteLine($"Order #{order.Id} - {order.OrderDate}");

                decimal total = 0;
                foreach (var op in order.OrderProducts)
                {
                    decimal lineTotal = op.Product.Price * op.Quantity;
                    total += lineTotal;
                    Console.WriteLine($"  {op.Product.Name} x{op.Quantity} = ${lineTotal}");
                }
                Console.WriteLine($"Order total: ${total}");

                if (order.Review != null)
                    Console.WriteLine($"Review: {order.Review.Rating}/5 - {order.Review.Comment}");
                else
                    Console.WriteLine("No review yet for this order.");
            }

            static void AddReview()
            {
                if (loggedInUserId == 0)
                {
                    Console.WriteLine("You must be logged in to add a review.");
                    return;
                }

                Console.Write("Enter order Id: ");
                if (!int.TryParse(Console.ReadLine(), out int orderId))
                {
                    Console.WriteLine("Invalid Id.");
                    return;
                }

                var order = context.Orders
                    .Include(o => o.Review)
                    .FirstOrDefault(o => o.Id == orderId);

                if (order == null)
                {
                    Console.WriteLine("Order not found.");
                    return;
                }

                if (order.UserId != loggedInUserId)
                {
                    Console.WriteLine("This order does not belong to you.");
                    return;
                }

                if (order.Review != null)
                {
                    Console.WriteLine("This order already has a review.");
                    return;
                }

                Console.Write("Rating (1-5): ");
                if (!int.TryParse(Console.ReadLine(), out int rating) || rating < 1 || rating > 5)
                {
                    Console.WriteLine("Invalid rating.");
                    return;
                }

                Console.Write("Comment: ");
                string comment = Console.ReadLine();

                var review = new Review { OrderId = orderId, Rating = rating, Comment = comment };
                context.Reviews.Add(review);
                context.SaveChanges();

                Console.WriteLine("Review added. Thank you!");
            }

            static void ViewReviewsForProduct()
            {
                Console.Write("Enter product Id: ");
                if (!int.TryParse(Console.ReadLine(), out int productId))
                {
                    Console.WriteLine("Invalid Id.");
                    return;
                }

                var product = context.Products.Find(productId);
                if (product == null)
                {
                    Console.WriteLine("Product not found.");
                    return;
                }

                // Touches all three relationship types: OrderProduct (M:N join) to find
                // the orders that included this product, then Review (1:1) for each order.
                var orderIds = context.OrderProducts
                    .Where(op => op.ProductId == productId)
                    .Select(op => op.OrderId)
                    .ToList();

                if (!orderIds.Any())
                {
                    Console.WriteLine("This product has not been ordered yet.");
                    return;
                }

                var reviews = context.Reviews
                    .Where(r => orderIds.Contains(r.OrderId))
                    .ToList();

                Console.WriteLine($"Reviews for '{product.Name}':");

                if (!reviews.Any())
                {
                    Console.WriteLine("  No reviews yet for this product.");
                    return;
                }

                foreach (var r in reviews)
                    Console.WriteLine($"  Order #{r.OrderId}: {r.Rating}/5 - {r.Comment}");
            }

            static void Logout()
            {
                if (loggedInUserId == 0)
                {
                    Console.WriteLine("No user is currently logged in.");
                    return;
                }

                loggedInUserId = 0;
                Console.WriteLine("Logged out successfully.");
            }
        }
    }
