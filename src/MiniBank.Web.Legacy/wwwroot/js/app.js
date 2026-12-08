'use strict';

var miniBank = angular.module('miniBank', ['ngRoute', 'ngSanitize']);

miniBank.config(['$routeProvider', function ($routeProvider) {
  $routeProvider
    .when('/customers', {
      templateUrl: 'views/customers.html',
      controller: 'CustomersController'
    })
    .when('/customers/:customerId', {
      templateUrl: 'views/customer.html',
      controller: 'CustomerController'
    })
    .when('/accounts/:accountId', {
      templateUrl: 'views/account.html',
      controller: 'AccountController'
    })
    .when('/transfer', {
      templateUrl: 'views/transfer.html',
      controller: 'TransferController'
    })
    .otherwise({ redirectTo: '/customers' });
}]);

// Notification globale (jQuery).
window.showToast = function (message, isError) {
  $('#toast')
    .stop(true, true)
    .toggleClass('error', !!isError)
    .text(message)
    .fadeIn(200)
    .delay(2500)
    .fadeOut(400);
};
