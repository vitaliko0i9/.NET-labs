namespace Lab5.Errors;

        public class NotFoundException : Exception
        {
            public NotFoundException(string entityName, object key) :
                base($"{entityName} ({key}) was not found.")
            {

            }
        }

        public class ConflictException : Exception
        {
            public ConflictException(string message) :
                base(message)
            {

            }
        }

        public class BusinessRuleException : Exception
        {
            public BusinessRuleException(string message) :
                base(message)
            {

            }
        }
