'use strict';

miniBank.controller('RatesController', ['$scope', 'BankApi', function ($scope, BankApi) {
  $scope.rates = {};
  BankApi.rates().then(function (snapshot) {
    $scope.rates = snapshot.rates;
  });
}]);

miniBank.controller('CustomersController', ['$scope', '$location', 'BankApi', function ($scope, $location, BankApi) {
  $scope.search = '';
  $scope.customers = [];
  $scope.loading = true;

  $scope.load = function () {
    $scope.loading = true;
    BankApi.customers($scope.search).then(function (customers) {
      $scope.customers = customers;
      $scope.loading = false;
    });
  };

  $scope.open = function (customer) {
    $location.path('/customers/' + customer.id);
  };

  $scope.load();
}]);

miniBank.controller('CustomerController', ['$scope', '$routeParams', '$location', 'BankApi', function ($scope, $routeParams, $location, BankApi) {
  BankApi.customer($routeParams.customerId).then(function (customer) {
    $scope.customer = customer;
  });

  BankApi.accountsOf($routeParams.customerId).then(function (accounts) {
    $scope.accounts = accounts;
  });

  $scope.open = function (account) {
    $location.path('/accounts/' + account.id);
  };
}]);

miniBank.controller('AccountController', ['$scope', '$routeParams', '$sce', 'BankApi', function ($scope, $routeParams, $sce, BankApi) {
  var accountId = $routeParams.accountId;
  $scope.page = 1;

  BankApi.account(accountId).then(function (account) {
    $scope.account = account;
  });

  BankApi.statement(accountId).then(function (statement) {
    $scope.statement = statement;
  });

  // Met en évidence le préfixe des références générées automatiquement (VIR-...).
  function formatReference(reference) {
    return reference.replace(/^(VIR-[0-9a-f]+)/, '<strong>$1</strong>');
  }

  $scope.loadTransfers = function (page) {
    BankApi.transfers(accountId, page).then(function (history) {
      angular.forEach(history.items, function (transfer) {
        transfer.referenceHtml = $sce.trustAsHtml(formatReference(transfer.reference));
      });
      $scope.history = history;
      $scope.page = page;
    });
  };

  $scope.loadTransfers(1);
}]);

miniBank.controller('TransferController', ['$scope', '$routeParams', 'BankApi', function ($scope, $routeParams, BankApi) {
  $scope.transfer = {
    sourceAccountId: $routeParams.from || '',
    targetAccountId: '',
    amount: null,
    reference: ''
  };
  $scope.result = null;
  $scope.sending = false;

  $scope.submit = function () {
    $scope.sending = true;
    $scope.result = null;

    BankApi.createTransfer($scope.transfer).then(function (created) {
      $scope.result = created;
      window.showToast('Virement exécuté');
    }, function (response) {
      var problem = response.data || {};
      window.showToast(problem.title || 'Le virement a échoué', true);
    }).finally(function () {
      $scope.sending = false;
    });
  };
}]);
