'use strict';

miniBank.factory('BankApi', ['$http', function ($http) {
  function data(response) {
    return response.data;
  }

  return {
    customers: function (search) {
      return $http.get('/api/customers', { params: { search: search } }).then(data);
    },
    customer: function (id) {
      return $http.get('/api/customers/' + id).then(data);
    },
    accountsOf: function (customerId) {
      return $http.get('/api/accounts', { params: { customerId: customerId } }).then(data);
    },
    account: function (id) {
      return $http.get('/api/accounts/' + id).then(data);
    },
    statement: function (id) {
      return $http.get('/api/accounts/' + id + '/statement').then(data);
    },
    transfers: function (accountId, page) {
      return $http.get('/api/transfers', { params: { accountId: accountId, page: page, pageSize: 20 } }).then(data);
    },
    createTransfer: function (transfer) {
      return $http.post('/api/transfers', transfer).then(data);
    },
    rates: function () {
      return $http.get('/api/fx/rates').then(data);
    }
  };
}]);
